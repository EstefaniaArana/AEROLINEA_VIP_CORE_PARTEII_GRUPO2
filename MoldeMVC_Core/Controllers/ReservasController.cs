using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace MoldeMVC_Core.Controllers
{
    // RESERVAS DEL CLIENTE (pantallas 8, 9, 10, 13 y 14).
    // Flujo: SeleccionAsiento -> DatosPasajeros -> Resumen -> Confirmar -> Compras/Pagar
    // La selección viaja en CAMPOS OCULTOS del formulario (vuelos, cantidad, asientos "vueloId|numero"
    // y los datos de cada pasajero). No se usa sesión ni serialización. En cada paso el servidor
    // vuelve a validar todo con datos frescos de MongoDB.
    [Authorize]
    public class ReservasController : Controller
    {
        private readonly AerolineaMongoContext _context;

        public ReservasController(AerolineaMongoContext context)
        {
            _context = context;
        }

        private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        private bool EsPersonal => User.IsInRole(RolesSistema.Superusuario) || User.IsInRole(RolesSistema.Administrador) || User.IsInRole(RolesSistema.Counter);

        // ---------- PANTALLA 8: SELECCIÓN DE VUELO Y ASIENTO ----------  @model List<Vuelo>
        public async Task<IActionResult> SeleccionAsiento(string? id, string? tramo2, int? pasajeros)
        {
            int cantidad = pasajeros ?? 1;
            var ids = new List<string?> { id, tramo2 }.Where(x => x != null).Select(x => x!).ToList();
            if (!AerolineaMongoContext.IdValido(id) || ids.Any(x => !AerolineaMongoContext.IdValido(x)) || cantidad < 1 || cantidad > Aeronave.CapacidadMaxima)
            {
                TempData["Error"] = "Seleccione un vuelo y entre 1 y 7 pasajeros.";
                return RedirectToAction("Buscar", "Vuelos");
            }

            await _context.LiberarReservasVencidasAsync();
            var (vuelos, error) = await CargarVuelosConMapaAsync(ids, cantidad);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Buscar", "Vuelos");
            }

            ViewBag.Cantidad = cantidad;
            return View(vuelos);
        }

        // ---------- PANTALLA 9: DATOS DE LOS PASAJEROS ----------  @model List<Pasajero>
        // asientos llega como "vueloId|numero" desde los checkbox del mapa
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DatosPasajeros(List<string> vuelos, int cantidad, List<string> asientos)
        {
            var (seleccion, error) = await ArmarSeleccionAsync(vuelos, cantidad, asientos);
            if (error != null)
                return VolverASeleccion(error, vuelos, cantidad);

            await CargarTiposAsync();
            ViewBag.Vuelos = vuelos;
            ViewBag.Cantidad = cantidad;
            ViewBag.Asientos = asientos;
            ViewBag.Seleccion = seleccion;
            return View(Enumerable.Range(0, cantidad).Select(_ => new Pasajero()).ToList());
        }

        // ---------- PANTALLA 10: RESUMEN (todavía NO guarda) ----------  @model List<Asignacion>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resumen(List<Pasajero> pasajeros, List<string> vuelos, int cantidad, List<string> asientos)
        {
            var (seleccion, error) = await ArmarSeleccionAsync(vuelos, cantidad, asientos);
            if (error != null)
                return VolverASeleccion(error, vuelos, cantidad);

            // RF-017, RF-024, RF-051: reglas de los pasajeros (Data Annotations + reglas del modelo)
            ValidarPasajeros(pasajeros, cantidad);
            if (!ModelState.IsValid)
            {
                await CargarTiposAsync();
                ViewBag.Vuelos = vuelos;
                ViewBag.Cantidad = cantidad;
                ViewBag.Asientos = asientos;
                ViewBag.Seleccion = seleccion;
                return View(nameof(DatosPasajeros), pasajeros);
            }

            ViewBag.Vuelos = vuelos;
            ViewBag.Cantidad = cantidad;
            ViewBag.Asientos = asientos;
            ViewBag.Pasajeros = pasajeros;
            return View(await ArmarResumenAsync(seleccion, pasajeros));
        }

        // ---------- CONFIRMAR: guarda la reserva PENDIENTE ----------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirmar(List<Pasajero> pasajeros, List<string> vuelos, int cantidad, List<string> asientos, string? accion, bool acepta)
        {
            // 1) Verificación doble: la disponibilidad se revisa otra vez justo antes de guardar
            var (seleccion, error) = await ArmarSeleccionAsync(vuelos, cantidad, asientos);
            if (error != null)
                return VolverASeleccion(error, vuelos, cantidad);

            ValidarPasajeros(pasajeros, cantidad);
            if (!ModelState.IsValid || !acepta)
            {
                ViewBag.Error = !acepta ? "Debe aceptar las condiciones de la reserva." : "Revise los datos de los pasajeros.";
                ViewBag.Vuelos = vuelos;
                ViewBag.Cantidad = cantidad;
                ViewBag.Asientos = asientos;
                ViewBag.Pasajeros = pasajeros;
                return View(nameof(Resumen), await ArmarResumenAsync(seleccion, pasajeros));
            }

            var ahora = Reloj.Ahora;
            var tipos = await _context.DescripcionesAsync("TipoDocumentoIdentidad");
            var vueloIds = seleccion.Select(s => s.VueloId).Distinct().ToList();
            var insertadas = new List<string>();
            Reserva? reserva = null;
            try
            {
                // 2) Pasajeros: si ya existe uno con el mismo documento se reutiliza
                var idsPasajeros = new List<string>();
                foreach (var p in pasajeros)
                {
                    p.Normalizar(tipos);
                    var existente = await _context.Pasajeros.Find(x => x.TipoDocumento.Codigo == p.TipoDocumento.Codigo && x.NumeroDocumento == p.NumeroDocumento).FirstOrDefaultAsync();
                    if (existente == null)
                    {
                        p.Id = null;
                        p.IdSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Pasajeros);
                        p.FechaRegistro = ahora;
                        await _context.Pasajeros.InsertOneAsync(p);
                        existente = p;
                    }
                    idsPasajeros.Add(existente.Id!);
                }

                // 3) Reserva PENDIENTE (expira en 15 min si no se paga)
                reserva = Reserva.Nueva(await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Reservas), UsuarioId, ahora);
                await _context.Reservas.InsertOneAsync(reserva);

                // 4) Asignaciones: el pasajero 1 recibe el primer asiento de cada vuelo, el 2 el segundo...
                int idSql = await AerolineaMongoContext.SiguienteIdSqlAsync(_context.Asignaciones);
                foreach (var vueloId in vueloIds)
                {
                    var asientosVuelo = seleccion.Where(s => s.VueloId == vueloId).OrderBy(s => s.NumeroAsiento).ToList();
                    for (int i = 0; i < asientosVuelo.Count; i++)
                    {
                        var a = Asignacion.Nueva(idSql++, reserva.Id!, idsPasajeros[i], vueloId, asientosVuelo[i].NumeroAsiento, asientosVuelo[i].ImporteTramo, ahora);
                        await _context.Asignaciones.InsertOneAsync(a);
                        insertadas.Add(a.Id!);
                    }
                }

                // 5) Control de concurrencia (RF-050): si otra persona tomó el mismo asiento a la vez,
                //    gana la asignación que se insertó primero (ObjectId menor) y la otra se compensa
                var despues = await _context.AsignacionesQueOcupanAsync(vueloIds);
                if (Asignacion.PierdeConcurrencia(insertadas, despues) || despues.GroupBy(a => a.VueloId).Any(g => g.Count() > Aeronave.CapacidadMaxima))
                    throw new InvalidOperationException("ASIENTO_TOMADO");
            }
            catch (Exception ex)
            {
                // COMPENSACIÓN (RNF-012): se deshace lo insertado para no dejar estados parciales
                if (insertadas.Count > 0)
                    await _context.Asignaciones.DeleteManyAsync(Builders<Asignacion>.Filter.In(a => a.Id, insertadas));
                if (reserva?.Id != null)
                    await _context.Reservas.DeleteOneAsync(r => r.Id == reserva.Id);

                return VolverASeleccion(ex.Message == "ASIENTO_TOMADO"
                    ? "Otro cliente tomó uno de los asientos al mismo tiempo. Elija otro asiento."
                    : "No se pudo guardar la reserva. Intente nuevamente.", vuelos, cantidad);
            }

            TempData["Ok"] = "Reserva " + reserva.CodigoReserva + " registrada (pendiente de pago hasta " + reserva.VenceTexto + ").";
            return accion == "pagar"
                ? RedirectToAction("Pagar", "Compras", new { id = reserva.Id })
                : RedirectToAction("Confirmacion", "Compras", new { id = reserva.Id });
        }

        // ---------- PANTALLA 13: MIS RESERVAS ----------  @model List<Reserva>
        public async Task<IActionResult> MisReservas(string? estado, DateTime? desde, DateTime? hasta)
        {
            await _context.LiberarReservasVencidasAsync();
            var filtro = Builders<Reserva>.Filter.Eq(r => r.UsuarioId, UsuarioId);     // RF-027: solo las propias
            if (!string.IsNullOrEmpty(estado))
                filtro &= Builders<Reserva>.Filter.Eq(r => r.Estado, estado);

            var reservas = await _context.EnlazarReservasAsync(await _context.Reservas.Find(filtro).SortByDescending(r => r.IdSql).ToListAsync());

            if (desde != null && hasta != null && hasta < desde)
                ViewBag.Error = "La fecha «Hasta» no puede ser anterior a «Desde».";
            else
            {
                if (desde != null) reservas = reservas.Where(r => r.FechaViaje >= desde.Value.Date).ToList();
                if (hasta != null) reservas = reservas.Where(r => r.FechaViaje <= hasta.Value.Date).ToList();
            }

            ViewBag.Estados = new SelectList(await _context.CatalogoAsync("EstadoReserva"), "Codigo", "Descripcion", estado);
            ViewBag.Desde = desde?.ToString("yyyy-MM-dd");
            ViewBag.Hasta = hasta?.ToString("yyyy-MM-dd");
            ViewBag.Ahora = Reloj.Ahora;
            return View(reservas);
        }

        // ---------- PANTALLA 14: GESTIÓN Y CANCELACIÓN ----------  @model Reserva
        public async Task<IActionResult> Gestionar(string? id)
        {
            var reserva = await _context.ReservaEnlazadaAsync(id);
            if (reserva == null)
                return NotFound();
            if (reserva.UsuarioId != UsuarioId && !EsPersonal)
                return Forbid();           // RF-033: no se ven reservas ajenas

            ViewBag.Motivo = reserva.MotivoNoCancelable(Reloj.Ahora);
            ViewBag.Ahora = Reloj.Ahora;
            return View(reserva);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancelar(string id, string? motivo)
        {
            var reserva = await _context.ReservaEnlazadaAsync(id);
            if (reserva == null)
                return NotFound();
            if (reserva.UsuarioId != UsuarioId && !EsPersonal)
                return Forbid();

            var ahora = Reloj.Ahora;
            string? error = reserva.MotivoNoCancelable(ahora);
            if (error == null && (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length < 10 || motivo.Length > 300))
                error = "El motivo debe tener entre 10 y 300 caracteres.";
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(Gestionar), new { id });
            }

            // Transición aprobada: reserva CANCELADA, asientos liberados y compra anulada
            await _context.Reservas.UpdateOneAsync(r => r.Id == id, Builders<Reserva>.Update.Set(r => r.Estado, "CANCELADA"));
            await _context.Asignaciones.UpdateManyAsync(
                Builders<Asignacion>.Filter.Eq(a => a.ReservaId, id) & Builders<Asignacion>.Filter.In(a => a.Estado, Asignacion.EstadosQueOcupan),
                Builders<Asignacion>.Update.Set(a => a.Estado, "CANCELADA"));
            if (reserva.Compra != null && reserva.Compra.Estado != "ANULADA")
            {
                reserva.Compra.Anular(await _context.SiguienteIdSqlEmbebidoAsync("comprobantes"), ahora);
                await _context.Compras.ReplaceOneAsync(c => c.Id == reserva.Compra.Id, reserva.Compra);
            }

            TempData["Ok"] = "Reserva " + reserva.CodigoReserva + " cancelada. Los asientos quedaron libres.";
            // El counter vuelve a su pantalla; el administrador al detalle de la reserva
            if (EsPersonal && reserva.UsuarioId != UsuarioId)
                return User.IsInRole(RolesSistema.Counter) && !User.IsInRole(RolesSistema.Administrador) && !User.IsInRole(RolesSistema.Superusuario)
                    ? RedirectToAction("Index", "Counter", new { codigo = reserva.CodigoReserva })
                    : RedirectToAction("Details", "Reserva", new { id });
            return RedirectToAction(nameof(MisReservas));
        }

        // ---------- Ayudas ----------

        // Vuelve a la pantalla 8 mostrando el motivo
        private IActionResult VolverASeleccion(string error, List<string> vuelos, int cantidad)
        {
            TempData["Error"] = error;
            if (vuelos.Count == 0 || !AerolineaMongoContext.IdValido(vuelos[0]))
                return RedirectToAction("Buscar", "Vuelos");
            return RedirectToAction(nameof(SeleccionAsiento), new { id = vuelos[0], tramo2 = vuelos.Skip(1).FirstOrDefault(), pasajeros = cantidad });
        }

        // Convierte los asientos elegidos ("vueloId|numero") en asignaciones y valida contra MongoDB:
        // cada vuelo debe tener exactamente "cantidad" asientos y todos deben estar libres (RF-014, RF-015)
        private async Task<(List<Asignacion> Seleccion, string? Error)> ArmarSeleccionAsync(List<string> vuelos, int cantidad, List<string> asientos)
        {
            var seleccion = new List<Asignacion>();
            if (cantidad < 1 || cantidad > Aeronave.CapacidadMaxima)
                return (seleccion, "La cantidad de pasajeros debe estar entre 1 y 7.");

            var (lista, error) = await CargarVuelosConMapaAsync(vuelos, cantidad);
            if (error != null)
                return (seleccion, error);

            foreach (var v in lista)
            {
                var elegidos = Asignacion.AsientosElegidos(asientos, v.Id!);
                if (elegidos.Count != cantidad)
                    return (seleccion, "Elija " + cantidad + " asiento(s) en el vuelo " + v.RutaTexto + ".");
                if (elegidos.Any(n => !v.Asientos.Any(s => s.NumeroAsiento == n && s.Libre)))
                    return (seleccion, "Uno de los asientos elegidos ya no está disponible (RF-014).");
                seleccion.AddRange(elegidos.Select(n => new Asignacion { VueloId = v.Id!, NumeroAsiento = n, ImporteTramo = v.Precio }));
            }
            return (seleccion, null);
        }

        // RF-017 (pasajero repetido) y cantidad correcta; Data Annotations ya las validó el model binding
        private void ValidarPasajeros(List<Pasajero> pasajeros, int cantidad)
        {
            if (pasajeros.Count != cantidad)
                ModelState.AddModelError("", "Debe registrar " + cantidad + " pasajero(s).");
            if (Pasajero.HayDocumentosRepetidos(pasajeros))
                ModelState.AddModelError("", "Hay pasajeros repetidos (mismo documento): un pasajero no puede ocupar dos asientos del mismo vuelo (RF-017).");
        }

        // Carga los vuelos con su mapa de asientos y valida que se puedan vender
        private async Task<(List<Vuelo> Vuelos, string? Error)> CargarVuelosConMapaAsync(List<string> ids, int cantidad)
        {
            if (ids.Count == 0 || ids.Count > 2 || ids.Any(x => !AerolineaMongoContext.IdValido(x)))
                return (new List<Vuelo>(), "Vuelo no válido (RF-048).");

            var vuelos = await _context.Vuelos.Find(Builders<Vuelo>.Filter.In(v => v.Id, ids)).ToListAsync();
            vuelos = ids.Select(i => vuelos.FirstOrDefault(v => v.Id == i)).Where(v => v != null).Select(v => v!).ToList();
            if (vuelos.Count != ids.Count)
                return (vuelos, "El vuelo seleccionado no existe (RF-048).");

            var estados = await _context.EstadosVisualesAsync();
            var ocupadas = await _context.AsignacionesQueOcupanAsync(ids);
            var ahora = Reloj.Ahora;
            foreach (var v in vuelos)
            {
                Aeronave? aeronave = v.Aeronave == null ? null : await _context.Aeronaves.Find(a => a.Id == v.Aeronave.AeronaveId).FirstOrDefaultAsync();
                v.CalcularAsientos(aeronave, ocupadas, estados);
                string? motivo = v.MotivoNoVendible(cantidad, ahora);
                if (motivo != null)
                    return (vuelos, v.RutaTexto + ": " + motivo);
            }
            if (vuelos.Count == 2 && !vuelos[0].ConectaCon(vuelos[1]))
                return (vuelos, "Los vuelos no forman una conexión válida.");
            return (vuelos, null);
        }

        // Enlaza la selección (asientos) con pasajeros y vuelos para mostrar el resumen
        private async Task<List<Asignacion>> ArmarResumenAsync(List<Asignacion> seleccion, List<Pasajero> pasajeros)
        {
            var vueloIds = seleccion.Select(s => s.VueloId).Distinct().ToList();
            var vuelos = (await _context.Vuelos.Find(Builders<Vuelo>.Filter.In(v => v.Id, vueloIds)).ToListAsync()).ToDictionary(v => v.Id!);
            var resultado = new List<Asignacion>();
            foreach (var vueloId in vueloIds)
            {
                var asientos = seleccion.Where(s => s.VueloId == vueloId).OrderBy(s => s.NumeroAsiento).ToList();
                for (int i = 0; i < asientos.Count && i < pasajeros.Count; i++)
                {
                    asientos[i].Enlazar(pasajeros[i], vuelos.GetValueOrDefault(vueloId));
                    resultado.Add(asientos[i]);
                }
            }
            ViewBag.Total = resultado.Sum(a => a.ImporteTramo);
            return resultado;
        }

        private async Task CargarTiposAsync()
        {
            ViewBag.Tipos = new SelectList(await _context.CatalogoAsync("TipoDocumentoIdentidad"), "Codigo", "Descripcion");
        }
    }
}

using System.Net;
using MongoDB.Driver;
using MoldeMVC_Core.Models;

namespace AerolineaVIP.Pruebas.Integracion
{
    // MOD-02 / MOD-03 · Itinerarios, flota y disponibilidad (CP-005 a CP-013)
    [Collection("Aerolinea")]
    public class CasosBusquedaYFlota
    {
        private readonly FabricaAerolinea _fabrica;

        public CasosBusquedaYFlota(FabricaAerolinea fabrica)
        {
            _fabrica = fabrica;
        }

        private static string Fecha(DateTime d) => d.ToString("yyyy-MM-dd");

        private static DateTime ProximoDia(int diaSemana, int desdeDias = 1)
        {
            var f = DateTime.Today.AddDays(desdeDias);
            while (Vuelo.DiaSemanaDe(f) != diaSemana) f = f.AddDays(1);
            return f;
        }

        [Fact]
        [Trait("Caso", "CP-005")]
        [Trait("Prioridad", "Alta")]
        public async Task CP005_BusquedaPorOrigenDestinoYFecha_MuestraVuelosCoincidentes()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "GYE");

            string html = await _fabrica.NuevoCliente().HtmlAsync($"/Vuelos/Resultados?origen=UIO&destino=GYE&fecha={Fecha(vuelo.FechaOperacion)}&pasajeros=1");

            Assert.Contains("Quito → Guayaquil", html);
            Assert.Contains(vuelo.Codigo, html);
            Assert.Contains("/Reservas/SeleccionAsiento/" + vuelo.Id, html);
        }

        [Fact]
        [Trait("Caso", "CP-006")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP006_BusquedaEnDiaSinOperacion_NoPresentaVuelos()
        {
            var lunes = ProximoDia(1, 2);   // Quito - Guayaquil opera martes, jueves, sábado y domingo (no lunes)

            string html = await _fabrica.NuevoCliente().HtmlAsync($"/Vuelos/Resultados?origen=UIO&destino=GYE&fecha={Fecha(lunes)}&pasajeros=1");

            Assert.Contains("No hay vuelos ese día", html);
            Assert.DoesNotContain("/Reservas/SeleccionAsiento/", html);
        }

        [Fact]
        [Trait("Caso", "CP-006")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP006_ProgramarVueloEnDiaNoAutorizado_EsRechazado()
        {
            var admin = _fabrica.NuevoCliente();
            await admin.LoginAsync("admin", "Admin123*");

            var respuesta = await admin.PostFormAsync("/Vuelo/Create", new Dictionary<string, string>
            {
                ["FechaOperacion"] = Fecha(ProximoDia(1, 15)),   // un lunes
                ["Estado"] = "PROGRAMADO",
                ["frecuenciaIdSql"] = "1"                         // frecuencia de los martes
            });

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("(RT-02)", await ClienteWeb.TextoAsync(respuesta));
        }

        [Fact]
        [Trait("Caso", "CP-007")]
        [Trait("Prioridad", "Alta")]
        public async Task CP007_DetalleDelVuelo_MuestraHorarioYSentidoCorrectos()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "GYE", frecuencia: 1);   // martes 09:00 - 10:00

            string html = await _fabrica.NuevoCliente().HtmlAsync("/Vuelos/Disponibilidad/" + vuelo.Id + "?pasajeros=1");

            Assert.Contains("09:00 - 10:00", html);
            Assert.Contains("Quito → Guayaquil", html);
        }

        [Fact]
        [Trait("Caso", "CP-008")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP008_ViajeAGalapagos_SeOfreceConEscalaEnGuayaquil()
        {
            var domingo = ProximoDia(7);

            string html = await _fabrica.NuevoCliente().HtmlAsync($"/Vuelos/Resultados?origen=UIO&destino=GPS&fecha={Fecha(domingo)}&pasajeros=1");

            Assert.Contains("Escala:", html);
            Assert.Contains("GYE → GPS", html);
        }

        [Fact]
        [Trait("Caso", "CP-008")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP008_ItinerarioGalapagos_MuestraCuatroTramosEnOrden()
        {
            var itinerario = await _fabrica.Mongo.Itinerarios.Find(i => i.Referencia == "IT-20261108").FirstAsync();
            var admin = _fabrica.NuevoCliente();
            await admin.LoginAsync("admin", "Admin123*");

            string html = await admin.HtmlAsync("/Itinerario/Details/" + itinerario.Id);

            int t1 = html.IndexOf("Quito → Guayaquil");
            int t2 = html.IndexOf("Guayaquil → Galápagos", Math.Max(t1, 0));
            int t3 = html.IndexOf("Galápagos → Guayaquil", Math.Max(t2, 0));
            int t4 = html.IndexOf("Guayaquil → Quito", Math.Max(t3, 0));
            Assert.Equal(4, itinerario.Tramos.Count);
            Assert.True(t1 >= 0 && t2 > t1 && t3 > t2 && t4 > t3, "Los 4 tramos no aparecen en el orden correcto.");
        }

        [Fact]
        [Trait("Caso", "CP-009")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP009_OctavoPasajero_EsRechazado()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("MEC", "UIO", minimoLibres: 7);
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);

            // Se ocupan los 7 asientos con reservas reales
            for (int asiento = 1; asiento <= 7; asiento++)
                Assert.NotNull((await cliente.ReservarAsync(vuelo.Id!, asiento)).ReservaId);

            // Octavo pasajero: el vuelo ya no se ofrece y no se puede confirmar otro asiento
            var seleccion = await cliente.GetAsync("/Reservas/SeleccionAsiento/" + vuelo.Id + "?pasajeros=1");
            Assert.Contains("Sin asientos disponibles", await cliente.SeguirAsync(seleccion));
            var (octava, _) = await cliente.ReservarAsync(vuelo.Id!, 1);
            Assert.Null(octava);
            Assert.Equal(7, (await _fabrica.Mongo.AsignacionesQueOcupanAsync(new[] { vuelo.Id! })).Count);
        }

        [Fact]
        [Trait("Caso", "CP-010")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP010_AeronaveConConflictoHorario_NoSeAsigna()
        {
            var martes = ProximoDia(2, 15);
            var aeronave = await _fabrica.Mongo.Aeronaves.Find(a => a.Matricula == "AV-01").FirstAsync();
            var ruta = await _fabrica.Mongo.Rutas.Find(r => r.IdSql == 1).FirstAsync();

            // Vuelo existente de AV-01 de 09:30 a 10:30 ese martes
            await _fabrica.Mongo.Vuelos.InsertOneAsync(new Vuelo
            {
                IdSql = await MoldeMVC_Core.Data.AerolineaMongoContext.SiguienteIdSqlAsync(_fabrica.Mongo.Vuelos),
                FechaOperacion = Reloj.Normalizar(martes),
                Estado = "PROGRAMADO",
                Ruta = new RutaVuelo { RutaId = ruta.Id!, TarifaReferencial = ruta.TarifaReferencial, Origen = ruta.Origen, Destino = ruta.Destino },
                Frecuencia = new FrecuenciaVuelo { IdSql = 9002, DiaSemana = 2, HoraSalida = "09:30:00", HoraLlegada = "10:30:00" },
                Aeronave = aeronave.ComoResumen()
            });
            var admin = _fabrica.NuevoCliente();
            await admin.LoginAsync("admin", "Admin123*");

            // Nuevo vuelo de 09:00 a 10:00 con la misma aeronave
            var respuesta = await admin.PostFormAsync("/Vuelo/Create", new Dictionary<string, string>
            {
                ["FechaOperacion"] = Fecha(martes),
                ["Estado"] = "PROGRAMADO",
                ["frecuenciaIdSql"] = "1",
                ["aeronaveId"] = aeronave.Id!
            });

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("(RT-03)", await ClienteWeb.TextoAsync(respuesta));
            Assert.Equal(0, await _fabrica.Mongo.Vuelos.CountDocumentsAsync(v => v.FechaOperacion == Reloj.Normalizar(martes) && v.Frecuencia.IdSql == 1));
        }

        [Fact]
        [Trait("Caso", "CP-011")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP011_AeronaveNoDisponible_NoSeAsignaAVueloNuevo()
        {
            var martes = ProximoDia(2, 22);
            var aeronave = await _fabrica.Mongo.Aeronaves.Find(a => a.Matricula == "AV-03").FirstAsync();
            await _fabrica.Mongo.Aeronaves.UpdateOneAsync(a => a.Id == aeronave.Id, Builders<Aeronave>.Update.Set(a => a.Estado, "NO_DISPONIBLE"));
            try
            {
                var admin = _fabrica.NuevoCliente();
                await admin.LoginAsync("admin", "Admin123*");

                var respuesta = await admin.PostFormAsync("/Vuelo/Create", new Dictionary<string, string>
                {
                    ["FechaOperacion"] = Fecha(martes),
                    ["Estado"] = "PROGRAMADO",
                    ["frecuenciaIdSql"] = "1",
                    ["aeronaveId"] = aeronave.Id!
                });

                Assert.Contains("no está disponible", await ClienteWeb.TextoAsync(respuesta));
                Assert.Equal(0, await _fabrica.Mongo.Vuelos.CountDocumentsAsync(v => v.FechaOperacion == Reloj.Normalizar(martes) && v.Frecuencia.IdSql == 1));
            }
            finally
            {
                await _fabrica.Mongo.Aeronaves.UpdateOneAsync(a => a.Id == aeronave.Id, Builders<Aeronave>.Update.Set(a => a.Estado, "DISPONIBLE"));
            }
        }

        [Fact]
        [Trait("Caso", "CP-012")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP012_AsientoYaOcupado_SegundaAsignacionRechazada()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "MEC");
            int asiento = await _fabrica.AsientoLibreAsync(vuelo.Id!);
            var primero = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var segundo = await ClienteWeb.PasajeroNuevoAsync(_fabrica);

            Assert.NotNull((await primero.ReservarAsync(vuelo.Id!, asiento)).ReservaId);

            // El segundo cliente intenta el mismo asiento en la pantalla de selección y al confirmar
            var datos = await segundo.PostFormAsync("/Reservas/DatosPasajeros", new Dictionary<string, string>
            {
                ["vuelos"] = vuelo.Id!,
                ["cantidad"] = "1",
                ["asientos"] = vuelo.Id + "|" + asiento
            });
            Assert.Contains("ya no está disponible", await segundo.SeguirAsync(datos));
            Assert.Null((await segundo.ReservarAsync(vuelo.Id!, asiento)).ReservaId);
            Assert.Equal(1, await _fabrica.OcupacionDelAsientoAsync(vuelo.Id!, asiento));
        }

        [Fact]
        [Trait("Caso", "CP-013")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP013_SolicitudesSimultaneasDelMismoAsiento_SoloUnaTieneExito()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("GYE", "UIO");
            int asiento = await _fabrica.AsientoLibreAsync(vuelo.Id!);
            var a = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var b = await ClienteWeb.PasajeroNuevoAsync(_fabrica);

            var resultados = await Task.WhenAll(a.ReservarAsync(vuelo.Id!, asiento), b.ReservarAsync(vuelo.Id!, asiento));

            Assert.Equal(1, resultados.Count(r => r.ReservaId != null));
            Assert.Equal(1, await _fabrica.OcupacionDelAsientoAsync(vuelo.Id!, asiento));
        }
    }
}

using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Models;

namespace AerolineaVIP.Pruebas.Integracion
{
    // MOD-10 / RNF · Administración, reportes, integridad, validación, respaldo y trazabilidad
    // (CP-024 a CP-027, CP-031 y CP-032)
    [Collection("Aerolinea")]
    public class CasosAdministracion
    {
        private readonly FabricaAerolinea _fabrica;

        public CasosAdministracion(FabricaAerolinea fabrica)
        {
            _fabrica = fabrica;
        }

        private async Task<ClienteWeb> AdminAsync()
        {
            var admin = _fabrica.NuevoCliente();
            Assert.True(await admin.LoginAsync("admin", "Admin123*"));
            return admin;
        }

        [Fact]
        [Trait("Caso", "CP-024")]
        [Trait("Prioridad", "Alta")]
        public async Task CP024_Administrador_CreaYConsultaEntidades()
        {
            var admin = await AdminAsync();

            var crear = await admin.PostFormAsync("/Aeropuerto/Create", new Dictionary<string, string>
            {
                ["CodigoIATA"] = "LTX", ["Nombre"] = "Aeropuerto Cotopaxi (prueba)", ["Localidad"] = "Latacunga", ["Activo"] = "true"
            });

            Assert.Equal(HttpStatusCode.Redirect, crear.StatusCode);
            Assert.Contains("LTX", await admin.HtmlAsync("/Aeropuerto"));
            Assert.Contains("pasajero1", await admin.HtmlAsync("/Usuarios"));
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/Reserva")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/Admin")).StatusCode);   // dashboard MOD-12
        }

        [Fact]
        [Trait("Caso", "CP-024")]
        [Trait("Prioridad", "Alta")]
        public async Task CP024_Administrador_EditaUnaCuentaDeUsuario()
        {
            var cliente = _fabrica.NuevoCliente();
            Assert.Equal(HttpStatusCode.Redirect, (await cliente.RegistrarAsync("cp024_usuario", "cp024@prueba.ec", "Cliente123*")).StatusCode);
            string id;
            using (var scope = _fabrica.Services.CreateScope())
                id = (await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().FindByNameAsync("cp024_usuario"))!.Id;
            var admin = await AdminAsync();

            var respuesta = await admin.PostFormAsync("/Usuarios/Edit/" + id, new Dictionary<string, string>
            {
                ["Id"] = id, ["UserName"] = "cp024_usuario", ["Email"] = "cp024.nuevo@prueba.ec", ["PhoneNumber"] = "0991112233"
            });

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            using var scope2 = _fabrica.Services.CreateScope();
            var actualizado = await scope2.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().FindByIdAsync(id);
            Assert.Equal("cp024.nuevo@prueba.ec", actualizado!.Email);
        }

        [Fact]
        [Trait("Caso", "CP-025")]
        [Trait("Prioridad", "Media")]
        public async Task CP025_ReporteDeOcupacion_CoincideConLosDatos()
        {
            var admin = await AdminAsync();
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "GYE");
            string rango = $"desde={DateTime.Today.AddDays(-60):yyyy-MM-dd}&hasta={DateTime.Today.AddDays(10):yyyy-MM-dd}";

            string html = await admin.HtmlAsync("/Reportes?" + rango);
            var csv = await admin.GetAsync("/Reportes/Exportar?" + rango);
            string contenido = await csv.Content.ReadAsStringAsync();

            Assert.Contains("Ocupación por vuelo", html);
            Assert.Contains(vuelo.Codigo, html);
            Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
            Assert.Contains("Codigo;Fecha;Ruta", contenido);
            Assert.Contains(vuelo.Codigo + ";", contenido);
        }

        [Fact]
        [Trait("Caso", "CP-026")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP026_ReservaDeVueloInexistente_EsRechazada()
        {
            string inexistente = ObjectId.GenerateNewId().ToString();
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            long reservasAntes = await _fabrica.Mongo.Reservas.CountDocumentsAsync(FilterDefinition<Reserva>.Empty);

            var seleccion = await cliente.GetAsync("/Reservas/SeleccionAsiento/" + inexistente + "?pasajeros=1");
            var (reservaId, _) = await cliente.ReservarAsync(inexistente, 1);

            Assert.Contains("no existe (RF-048)", await cliente.SeguirAsync(seleccion));
            Assert.Null(reservaId);
            Assert.Equal(reservasAntes, await _fabrica.Mongo.Reservas.CountDocumentsAsync(FilterDefinition<Reserva>.Empty));
        }

        [Fact]
        [Trait("Caso", "CP-026")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP026_EliminarAeropuertoUsadoPorRutas_EsRechazado()
        {
            var admin = await AdminAsync();
            var quito = await _fabrica.Mongo.Aeropuertos.Find(a => a.CodigoIATA == "UIO").FirstAsync();

            var respuesta = await admin.PostFormAsync("/Aeropuerto/Delete/" + quito.Id, new Dictionary<string, string>());

            Assert.Contains("hay rutas que usan este aeropuerto", await admin.SeguirAsync(respuesta));
            Assert.Equal(1, await _fabrica.Mongo.Aeropuertos.CountDocumentsAsync(a => a.CodigoIATA == "UIO"));
        }

        [Fact]
        [Trait("Caso", "CP-027")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP027_DatosInvalidosSinValidacionDelNavegador_LosRechazaElServidor()
        {
            var counter = _fabrica.NuevoCliente();
            Assert.True(await counter.LoginAsync("counter1", "Counter123*"));

            var formato = await counter.PostFormAsync("/Pasajero/Create", new Dictionary<string, string>
            {
                ["TipoDocumento.Codigo"] = "CEDULA", ["NumeroDocumento"] = "1234567890",
                ["Nombres"] = "Juan123", ["Apellidos"] = "Pérez", ["Correo"] = "no-es-correo"
            });
            string html = await ClienteWeb.TextoAsync(formato);
            Assert.Equal(HttpStatusCode.OK, formato.StatusCode);
            Assert.Contains("Los nombres solo admiten letras.", html);
            Assert.Contains("Correo no válido.", html);

            var cedula = await counter.PostFormAsync("/Pasajero/Create", new Dictionary<string, string>
            {
                ["TipoDocumento.Codigo"] = "CEDULA", ["NumeroDocumento"] = "1234567890",
                ["Nombres"] = "Juan", ["Apellidos"] = "Pérez"
            });
            Assert.Contains("La cédula ecuatoriana no es válida", await ClienteWeb.TextoAsync(cedula));
            Assert.Equal(0, await _fabrica.Mongo.Pasajeros.CountDocumentsAsync(p => p.NumeroDocumento == "1234567890"));
        }

        [Fact]
        [Trait("Caso", "CP-027")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP027_TarjetaConLongitudIncorrecta_LaRechazaElServidor()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "GYE");
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, _) = await cliente.ReservarAsync(vuelo.Id!, await _fabrica.AsientoLibreAsync(vuelo.Id!));

            var respuesta = await cliente.PagarAsync(reservaId!, tarjeta: "41111111");

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("debe tener 16 dígitos", await ClienteWeb.TextoAsync(respuesta));
            Assert.Null(await _fabrica.CompraDeAsync(reservaId!));
        }

        [Fact]
        [Trait("Caso", "CP-031")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP031_RespaldoYRestauracion_RecuperaLosDatos()
        {
            // Simulación con el driver de lo que hacen mongodump / mongorestore sobre la colección vuelos
            var cliente = new MongoClient(_fabrica.Config["MongoConexion"]);
            var prueba = cliente.GetDatabase(_fabrica.BasePruebas).GetCollection<BsonDocument>("vuelos");
            string baseRespaldo = _fabrica.BasePruebas + "_Respaldo";
            await cliente.DropDatabaseAsync(baseRespaldo);
            var respaldo = cliente.GetDatabase(baseRespaldo).GetCollection<BsonDocument>("vuelos");

            var originales = await prueba.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
            await respaldo.InsertManyAsync(originales);                                  // respaldo
            await prueba.DeleteManyAsync(FilterDefinition<BsonDocument>.Empty);          // pérdida de datos
            var copia = await respaldo.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
            await prueba.InsertManyAsync(copia);                                         // restauración

            Assert.Equal(originales.Count, await prueba.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty));
            Assert.Equal(200, (int)(await _fabrica.NuevoCliente().GetAsync("/Vuelos/Buscar")).StatusCode);
            await cliente.DropDatabaseAsync(baseRespaldo);
        }

        [Fact]
        [Trait("Caso", "CP-032")]
        [Trait("Prioridad", "Alta")]
        public async Task CP032_OperacionCritica_QuedaRegistradaEnAuditoria()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "MEC");
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, _) = await cliente.ReservarAsync(vuelo.Id!, await _fabrica.AsientoLibreAsync(vuelo.Id!));
            Assert.NotNull(reservaId);

            // RF-049: se espera un documento con actor, fecha, operación y resultado en la colección de auditoría
            var nombres = await (await _fabrica.Mongo.Database.ListCollectionNamesAsync()).ToListAsync();
            Assert.True(nombres.Contains("auditoria"), "RF-049 no implementado: no existe la colección 'auditoria' (fuera del alcance de la primera entrega).");
            var auditoria = _fabrica.Mongo.Database.GetCollection<BsonDocument>("auditoria");
            Assert.True(await auditoria.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty) > 0);
        }
    }
}

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Data;
using MoldeMVC_Core.Models;

namespace AerolineaVIP.Pruebas.Integracion
{
    // Todas las pruebas de integración comparten UNA aplicación y se ejecutan en orden (sin paralelo)
    [CollectionDefinition("Aerolinea")]
    public class ColeccionAerolinea : ICollectionFixture<FabricaAerolinea> { }

    // FÁBRICA DE LA APLICACIÓN PARA PRUEBAS
    // 1) Copia AerolineaVIP_MongoBD -> AerolineaVIP_MongoBD_Pruebas (datos + índices). Las bases reales NO se tocan.
    // 2) Borra y recrea AerolineaCore_Identity_Pruebas: la app aplica la migración y crea roles/usuarios por código.
    // 3) Levanta la aplicación completa en memoria (WebApplicationFactory) apuntando a esas bases.
    // 4) Genera la programación de vuelos de los próximos 7 días con la misma pantalla del administrador.
    // 5) Inserta un vuelo que sale en 3 horas para probar el check-in dentro de su ventana.
    public class FabricaAerolinea : WebApplicationFactory<Program>, IAsyncLifetime
    {
        public IConfiguration Config { get; }
        public string BasePruebas => Config["MongoBasePruebas"]!;
        public string? VueloCheckInId { get; private set; }

        public FabricaAerolinea()
        {
            Config = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.pruebas.json", optional: false)
                .Build();

            // Las variables de entorno tienen prioridad sobre appsettings.json del proyecto web
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", Config["SqlServerPruebas"]);
            Environment.SetEnvironmentVariable("MongoDb__ConnectionString", Config["MongoConexion"]);
            Environment.SetEnvironmentVariable("MongoDb__DatabaseName", BasePruebas);
        }

        // Contexto de MongoDB de la aplicación (apunta a la base de pruebas)
        public AerolineaMongoContext Mongo => Services.GetRequiredService<AerolineaMongoContext>();

        public async Task InitializeAsync()
        {
            await CopiarBaseMongoAsync();
            await BorrarBaseIdentityAsync();

            // Arranca la app (migración + roles + usuarios iniciales)
            var admin = NuevoCliente();
            Assert.True(await admin.LoginAsync("admin", "Admin123*"), "No se pudo iniciar sesión como admin en la base de pruebas.");

            // Programación de 7 días desde mañana (Vuelo/Generar)
            var respuesta = await admin.PostFormAsync("/Vuelo/Generar", new Dictionary<string, string>
            {
                ["desde"] = DateTime.Today.AddDays(1).ToString("yyyy-MM-dd")
            });
            Assert.Equal(System.Net.HttpStatusCode.Redirect, respuesta.StatusCode);

            VueloCheckInId = await CrearVueloCheckInAsync();
        }

        Task IAsyncLifetime.DisposeAsync() => base.DisposeAsync().AsTask();

        public ClienteWeb NuevoCliente() => new ClienteWeb(CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        }));

        // ---------- Preparación de bases ----------

        private async Task CopiarBaseMongoAsync()
        {
            var cliente = new MongoClient(Config["MongoConexion"]);
            var origen = cliente.GetDatabase(Config["MongoBaseOrigen"]);
            await cliente.DropDatabaseAsync(BasePruebas);
            var destino = cliente.GetDatabase(BasePruebas);

            var nombres = await (await origen.ListCollectionNamesAsync()).ToListAsync();
            Assert.True(nombres.Contains("vuelos"), "La base " + Config["MongoBaseOrigen"] + " no tiene la colección vuelos: ejecute los scripts de database/.");

            foreach (var nombre in nombres)
            {
                var documentos = await origen.GetCollection<BsonDocument>(nombre).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
                var coleccion = destino.GetCollection<BsonDocument>(nombre);
                if (documentos.Count > 0)
                    await coleccion.InsertManyAsync(documentos);

                // Copia los índices (los únicos de idSql son parte del control de duplicados)
                var indices = await (await origen.GetCollection<BsonDocument>(nombre).Indexes.ListAsync()).ToListAsync();
                foreach (var indice in indices.Where(i => i["name"].AsString != "_id_"))
                {
                    var opciones = new CreateIndexOptions { Unique = indice.Contains("unique") && indice["unique"].ToBoolean() };
                    await coleccion.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
                        new BsonDocumentIndexKeysDefinition<BsonDocument>(indice["key"].AsBsonDocument), opciones));
                }
            }
        }

        private async Task BorrarBaseIdentityAsync()
        {
            var datos = new SqlConnectionStringBuilder(Config["SqlServerPruebas"]);
            string baseDatos = datos.InitialCatalog;
            Assert.EndsWith("_Pruebas", baseDatos);   // seguridad: nunca borrar la base real
            datos.InitialCatalog = "master";

            await using var conexion = new SqlConnection(datos.ConnectionString);
            await conexion.OpenAsync();
            await using var comando = conexion.CreateCommand();
            comando.CommandText = $"IF DB_ID('{baseDatos}') IS NOT NULL BEGIN ALTER DATABASE [{baseDatos}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{baseDatos}]; END";
            await comando.ExecuteNonQueryAsync();
        }

        // Vuelo UIO -> GYE que sale dentro de 3 horas (ventana de check-in abierta: 24 h a 1 h antes)
        private async Task<string> CrearVueloCheckInAsync()
        {
            var modelo = await Mongo.Vuelos.Find(v => v.Ruta.Origen.CodigoIATA == "UIO" && v.Ruta.Destino.CodigoIATA == "GYE" && v.Aeronave != null)
                .SortByDescending(v => v.FechaOperacion).FirstOrDefaultAsync();
            Assert.NotNull(modelo);

            var salida = Reloj.Ahora.AddHours(3);
            var vuelo = new Vuelo
            {
                IdSql = await AerolineaMongoContext.SiguienteIdSqlAsync(Mongo.Vuelos),
                FechaOperacion = Reloj.Normalizar(salida.Date),
                Estado = "CONFIRMADO",
                Ruta = modelo.Ruta,
                Frecuencia = new FrecuenciaVuelo
                {
                    IdSql = 9001,
                    DiaSemana = Vuelo.DiaSemanaDe(salida),
                    HoraSalida = salida.ToString("HH:mm:00"),
                    HoraLlegada = salida.AddHours(1).ToString("HH:mm:00")
                },
                Aeronave = modelo.Aeronave
            };
            await Mongo.Vuelos.InsertOneAsync(vuelo);
            return vuelo.Id!;
        }

        // ---------- Consultas de apoyo para las pruebas ----------

        // Vuelo futuro (desde mañana) de la ruta pedida, con aeronave y con más asientos libres
        public async Task<Vuelo> VueloFuturoAsync(string origen, string destino, int minimoLibres = 1, int? frecuencia = null, int desdeDias = 1)
        {
            var manana = Reloj.Normalizar(DateTime.Today.AddDays(desdeDias));
            var filtro = Builders<Vuelo>.Filter.Gte(v => v.FechaOperacion, manana)
                       & Builders<Vuelo>.Filter.Eq(v => v.Ruta.Origen.CodigoIATA, origen)
                       & Builders<Vuelo>.Filter.Eq(v => v.Ruta.Destino.CodigoIATA, destino)
                       & Builders<Vuelo>.Filter.Ne(v => v.Aeronave, null)
                       & Builders<Vuelo>.Filter.Eq(v => v.Estado, "PROGRAMADO");
            if (frecuencia != null)
                filtro &= Builders<Vuelo>.Filter.Eq(v => v.Frecuencia.IdSql, frecuencia.Value);

            var vuelos = await Mongo.VuelosConOcupacionAsync(filtro);
            var elegido = vuelos.Where(v => v.AsientosDisponibles >= minimoLibres).OrderByDescending(v => v.AsientosDisponibles).FirstOrDefault();
            Assert.True(elegido != null, $"No hay vuelos futuros {origen}->{destino} con {minimoLibres} asiento(s) libre(s).");
            return elegido!;
        }

        public async Task<Vuelo> VueloCheckInAsync() =>
            await Mongo.Vuelos.Find(v => v.Id == VueloCheckInId).FirstAsync();

        // Primer asiento libre (1 a 7) de un vuelo
        public async Task<int> AsientoLibreAsync(string vueloId)
        {
            var ocupados = (await Mongo.AsignacionesQueOcupanAsync(new[] { vueloId })).Select(a => a.NumeroAsiento).ToHashSet();
            return Enumerable.Range(1, 7).First(n => !ocupados.Contains(n));
        }

        public async Task<long> OcupacionDelAsientoAsync(string vueloId, int asiento) =>
            (await Mongo.AsignacionesQueOcupanAsync(new[] { vueloId })).Count(a => a.NumeroAsiento == asiento);

        public async Task<Reserva> ReservaAsync(string id) => await Mongo.Reservas.Find(r => r.Id == id).FirstAsync();
        public async Task<List<Asignacion>> AsignacionesDeAsync(string reservaId) => await Mongo.Asignaciones.Find(a => a.ReservaId == reservaId).ToListAsync();
        public async Task<Compra?> CompraDeAsync(string reservaId) => await Mongo.Compras.Find(c => c.ReservaId == reservaId).FirstOrDefaultAsync();
    }
}

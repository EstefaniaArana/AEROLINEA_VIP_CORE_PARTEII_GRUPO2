using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using MoldeMVC_Core.Models;

namespace AerolineaVIP.Pruebas.Unitarias
{
    // Objetos de prueba en memoria (sin base de datos) para las pruebas unitarias
    public static class DatosUnitarios
    {
        public const string IdUio = "6a0002000000000000000001";
        public const string IdGye = "6a0002000000000000000002";
        public const string IdMec = "6a0002000000000000000003";
        public const string IdGps = "6a0002000000000000000004";
        public const string IdAv01 = "6a0004000000000000000001";

        public static AeropuertoResumen Aeropuerto(string id, string iata, string ciudad) =>
            new AeropuertoResumen { AeropuertoId = id, CodigoIATA = iata, Nombre = "Aeropuerto " + ciudad, Localidad = ciudad };

        public static AeropuertoResumen Uio => Aeropuerto(IdUio, "UIO", "Quito");
        public static AeropuertoResumen Gye => Aeropuerto(IdGye, "GYE", "Guayaquil");
        public static AeropuertoResumen Mec => Aeropuerto(IdMec, "MEC", "Manta");
        public static AeropuertoResumen Gps => Aeropuerto(IdGps, "GPS", "Galápagos");

        // Aeronave Phenom 300E con sus 7 asientos
        public static Aeronave Aeronave(string estado = "DISPONIBLE", int capacidad = 7)
        {
            var a = new Aeronave { Id = IdAv01, IdSql = 1, Matricula = "AV-01", Estado = estado };
            a.Modelo.CapacidadAsientos = capacidad;
            a.GenerarAsientos();
            return a;
        }

        // Ruta Quito - Guayaquil: martes, jueves y sábado (Anexo A)
        public static Ruta RutaUioGye() => new Ruta
        {
            Id = "6a0003000000000000000001", IdSql = 1, Origen = Uio, Destino = Gye, TarifaReferencial = 450, Activa = true,
            Frecuencias = new List<FrecuenciaRuta>
            {
                new FrecuenciaRuta { IdSql = 1, DiaSemana = 2, HoraSalida = "09:00:00", HoraLlegada = "10:00:00", Activa = true },
                new FrecuenciaRuta { IdSql = 4, DiaSemana = 4, HoraSalida = "09:00:00", HoraLlegada = "10:00:00", Activa = true },
                new FrecuenciaRuta { IdSql = 7, DiaSemana = 6, HoraSalida = "09:00:00", HoraLlegada = "10:00:00", Activa = true }
            }
        };

        // Un vuelo en una fecha y horario dados (id formado con el número)
        public static Vuelo Vuelo(int numero, DateTime fecha, AeropuertoResumen origen, AeropuertoResumen destino,
            string salida, string llegada, int frecuencia = 1, bool conAeronave = true)
        {
            return new Vuelo
            {
                Id = "6a0005" + numero.ToString("x18"),
                IdSql = numero,
                FechaOperacion = DateTime.SpecifyKind(fecha.Date, DateTimeKind.Utc),
                Estado = "PROGRAMADO",
                Ruta = new RutaVuelo { RutaId = "6a0003000000000000000001", TarifaReferencial = 450, Origen = origen, Destino = destino },
                Frecuencia = new FrecuenciaVuelo { IdSql = frecuencia, DiaSemana = MoldeMVC_Core.Models.Vuelo.DiaSemanaDe(fecha), HoraSalida = salida, HoraLlegada = llegada },
                Aeronave = conAeronave ? Aeronave().ComoResumen() : null
            };
        }

        // Asignación que ocupa un asiento
        public static Asignacion Ocupa(string vueloId, int asiento, string estado = "CONFIRMADA", string? id = null) => new Asignacion
        {
            Id = id ?? "6a0009" + (vueloId.GetHashCode() & 0xffff).ToString("x6") + asiento.ToString("x12"),
            VueloId = vueloId,
            NumeroAsiento = asiento,
            Estado = estado,
            ImporteTramo = 450
        };

        // Próxima fecha (desde mañana) que cae en el día indicado (1 = lunes ... 7 = domingo)
        public static DateTime ProximoDia(int diaSemana)
        {
            var f = DateTime.Today.AddDays(1);
            while (MoldeMVC_Core.Models.Vuelo.DiaSemanaDe(f) != diaSemana) f = f.AddDays(1);
            return f;
        }

        public static Pasajero PasajeroValido() => new Pasajero
        {
            TipoDocumento = new TipoDocumento { Codigo = "CEDULA", Descripcion = "Cédula de identidad" },
            NumeroDocumento = "1710034065",
            Nombres = "Mariana Isabel",
            Apellidos = "Cevallos Ortiz",
            FechaNacimiento = new DateTime(1990, 5, 10),
            Correo = "mariana@ejemplo.com",
            Telefono = "0991000001"
        };

        // Valida un objeto con sus Data Annotations de la clase de metadatos + IValidatableObject.
        // En ASP.NET Core MVC aplica [ModelMetadataType]; fuera de MVC se registra la misma clase de
        // metadatos en TypeDescriptor para que Validator la lea (igual que [MetadataType]).
        public static List<ValidationResult> Validar<T>(T objeto, Type metadatos) where T : notnull
        {
            TypeDescriptor.AddProviderTransparent(new AssociatedMetadataTypeTypeDescriptionProvider(typeof(T), metadatos), typeof(T));
            var resultados = new List<ValidationResult>();
            Validator.TryValidateObject(objeto, new ValidationContext(objeto), resultados, validateAllProperties: true);
            return resultados;
        }
    }
}

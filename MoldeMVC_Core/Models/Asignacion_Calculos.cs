using System.Globalization;

namespace MoldeMVC_Core.Models
{
    // Clase parcial: reglas de la asignación de asiento y del check-in
    public partial class Asignacion
    {
        // Supuesto DP-08: el check-in abre 24 h antes y cierra 1 h antes de la salida
        public const int HorasAperturaCheckIn = 24;
        public const int HorasCierreCheckIn = 1;

        // Estados que ocupan asiento (además se leen del catálogo EstadoAsignacion.ocupaInventario)
        public static readonly string[] EstadosQueOcupan = { "PENDIENTE", "CONFIRMADA" };

        private Pasajero? _pasajero;
        private Vuelo? _vuelo;
        private string _codigoAsiento = "";
        private string _codigoReserva = "";

        public string ReservaCodigo => _codigoReserva;
        public void AsignarCodigoReserva(string? codigo) => _codigoReserva = codigo ?? "";

        public Pasajero? Pasajero => _pasajero;
        public Vuelo? Vuelo => _vuelo;
        public bool OcupaInventario => EstadosQueOcupan.Contains(Estado);
        public bool TieneCheckIn => CheckIn != null && CheckIn.Estado == "COMPLETADO";
        public string AsientoTexto => string.IsNullOrEmpty(_codigoAsiento) ? "Asiento " + NumeroAsiento : _codigoAsiento;
        public string ImporteTexto => "$ " + ImporteTramo.ToString("N2", CultureInfo.InvariantCulture);
        public string CheckInTexto => CheckIn == null ? "Pendiente" : Reloj.Bonito(CheckIn.Estado) + " " + CheckIn.FechaRegistro.ToString("dd/MM HH:mm");

        public void Enlazar(Pasajero? pasajero, Vuelo? vuelo, string? codigoAsiento = null)
        {
            _pasajero = pasajero;
            _vuelo = vuelo;
            if (codigoAsiento != null) _codigoAsiento = codigoAsiento;
        }

        // RF-035 / RF-037 / RT-05: devuelve el motivo por el que NO puede hacer check-in, o null
        public string? MotivoNoElegibleCheckIn(Reserva reserva, DateTime ahora)
        {
            if (reserva.Estado != "CONFIRMADA") return "La reserva no está pagada (estado " + Reloj.Bonito(reserva.Estado) + ").";
            if (Estado != "CONFIRMADA") return "El asiento está " + Reloj.Bonito(Estado) + ".";
            if (TieneCheckIn) return "Ya realizó el check-in.";
            if (_vuelo == null) return "Vuelo no encontrado.";
            if (_vuelo.Estado == "CANCELADO") return "El vuelo fue cancelado.";
            if (ahora < _vuelo.Salida.AddHours(-HorasAperturaCheckIn)) return "El check-in abre " + HorasAperturaCheckIn + " h antes de la salida.";
            if (ahora > _vuelo.Salida.AddHours(-HorasCierreCheckIn)) return "El check-in cerró " + HorasCierreCheckIn + " h antes de la salida.";
            return null;
        }

        // Lee los asientos elegidos de un vuelo: el formulario envía "vueloId|numero"
        public static List<int> AsientosElegidos(IEnumerable<string> asientos, string vueloId) =>
            asientos.Where(a => a != null && a.StartsWith(vueloId + "|"))
                    .Select(a => int.TryParse(a.Split('|')[1], out var n) ? n : 0)
                    .Where(n => n > 0)
                    .Distinct()
                    .ToList();

        // RF-050: si dos reservas toman el mismo asiento a la vez, gana la asignación insertada primero
        // (el ObjectId crece con el tiempo). Devuelve true si alguna de "mias" debe deshacerse.
        public static bool PierdeConcurrencia(List<string> mias, List<Asignacion> ocupadasDespues)
        {
            foreach (var id in mias)
            {
                var mia = ocupadasDespues.FirstOrDefault(a => a.Id == id);
                if (mia == null)
                    return true;
                bool hayAnterior = ocupadasDespues.Any(a => a.Id != id && a.VueloId == mia.VueloId
                    && a.NumeroAsiento == mia.NumeroAsiento && string.CompareOrdinal(a.Id, id) < 0);
                if (hayAnterior)
                    return true;
            }
            return false;
        }

        // Crea la asignación PENDIENTE de un asiento
        public static Asignacion Nueva(int idSql, string reservaId, string pasajeroId, string vueloId, int asiento, decimal importe, DateTime ahora) => new Asignacion
        {
            IdSql = idSql,
            ReservaId = reservaId,
            PasajeroId = pasajeroId,
            VueloId = vueloId,
            NumeroAsiento = asiento,
            ImporteTramo = importe,
            Estado = "PENDIENTE",
            FechaAsignacion = ahora,
            CheckIn = null
        };
    }
}

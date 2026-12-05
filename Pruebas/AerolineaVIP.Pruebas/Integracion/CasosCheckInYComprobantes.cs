using System.Net;
using MongoDB.Driver;
using MoldeMVC_Core.Models;

namespace AerolineaVIP.Pruebas.Integracion
{
    // MOD-07 / MOD-08 / MOD-09 · Check-in, comprobantes y counter (CP-020 a CP-023)
    [Collection("Aerolinea")]
    public class CasosCheckInYComprobantes
    {
        private readonly FabricaAerolinea _fabrica;

        public CasosCheckInYComprobantes(FabricaAerolinea fabrica)
        {
            _fabrica = fabrica;
        }

        // Reserva pagada de 1 pasajero en el vuelo indicado: devuelve (reservaId, código, cédula)
        private async Task<(string Id, string Codigo, string Cedula)> ReservaPagadaAsync(ClienteWeb cliente, Vuelo vuelo)
        {
            string cedula = DatosPrueba.Cedula();
            var (reservaId, _) = await cliente.ReservarAsync(vuelo.Id!, await _fabrica.AsientoLibreAsync(vuelo.Id!), cedula);
            Assert.NotNull(reservaId);
            await cliente.PagarAsync(reservaId!);
            return (reservaId!, (await _fabrica.ReservaAsync(reservaId!)).CodigoReserva!, cedula);
        }

        [Fact]
        [Trait("Caso", "CP-020")]
        [Trait("Prioridad", "Alta")]
        public async Task CP020_CheckInDentroDeLaVentana_SeRegistra()
        {
            var vuelo = await _fabrica.VueloCheckInAsync();   // sale en 3 horas
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, codigo, cedula) = await ReservaPagadaAsync(cliente, vuelo);
            var asignacion = (await _fabrica.AsignacionesDeAsync(reservaId)).Single();

            Assert.Contains("Elegible", await cliente.HtmlAsync($"/CheckIn?codigo={codigo}&documento={cedula}"));
            var respuesta = await cliente.PostFormAsync("/CheckIn/Confirmar", new Dictionary<string, string>
            {
                ["codigo"] = codigo, ["documento"] = cedula, ["asignaciones"] = asignacion.Id!
            });

            Assert.Contains("Check-in completado", await cliente.SeguirAsync(respuesta));
            var actualizada = (await _fabrica.AsignacionesDeAsync(reservaId)).Single();
            Assert.NotNull(actualizada.CheckIn);
            Assert.Equal("COMPLETADO", actualizada.CheckIn!.Estado);

            // MOD-08: la constancia de check-in se consulta desde Comprobantes
            Assert.Contains("Constancia de check-in", await cliente.HtmlAsync("/Comprobantes/CheckIn/" + asignacion.Id));
            Assert.Contains(codigo, await cliente.HtmlAsync("/Comprobantes"));
        }

        [Fact]
        [Trait("Caso", "CP-021")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP021_CheckInDeReservaAjena_EsDenegado()
        {
            var vuelo = await _fabrica.VueloCheckInAsync();
            var duenio = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var otro = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, codigo, cedula) = await ReservaPagadaAsync(duenio, vuelo);
            var asignacion = (await _fabrica.AsignacionesDeAsync(reservaId)).Single();

            Assert.Contains("No se encontró una reserva suya", await otro.HtmlAsync($"/CheckIn?codigo={codigo}&documento={cedula}"));
            await otro.PostFormAsync("/CheckIn/Confirmar", new Dictionary<string, string>
            {
                ["codigo"] = codigo, ["documento"] = cedula, ["asignaciones"] = asignacion.Id!
            });
            Assert.Null((await _fabrica.AsignacionesDeAsync(reservaId)).Single().CheckIn);
        }

        [Fact]
        [Trait("Caso", "CP-021")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP021_CheckInFueraDeLaVentana_EsDenegado()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "GYE", desdeDias: 3);   // sale en más de 24 h
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, codigo, cedula) = await ReservaPagadaAsync(cliente, vuelo);
            var asignacion = (await _fabrica.AsignacionesDeAsync(reservaId)).Single();

            var respuesta = await cliente.PostFormAsync("/CheckIn/Confirmar", new Dictionary<string, string>
            {
                ["codigo"] = codigo, ["documento"] = cedula, ["asignaciones"] = asignacion.Id!
            });

            Assert.Contains("El check-in abre", await cliente.SeguirAsync(respuesta));
            Assert.Null((await _fabrica.AsignacionesDeAsync(reservaId)).Single().CheckIn);
        }

        [Fact]
        [Trait("Caso", "CP-021")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP021_CheckInDeReservaNoPagada_EsDenegado()
        {
            var vuelo = await _fabrica.VueloCheckInAsync();
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            string cedula = DatosPrueba.Cedula();
            var (reservaId, _) = await cliente.ReservarAsync(vuelo.Id!, await _fabrica.AsientoLibreAsync(vuelo.Id!), cedula);
            string codigo = (await _fabrica.ReservaAsync(reservaId!)).CodigoReserva!;

            Assert.Contains("no está pagada", await cliente.HtmlAsync($"/CheckIn?codigo={codigo}&documento={cedula}"));
        }

        [Fact]
        [Trait("Caso", "CP-022")]
        [Trait("Prioridad", "Alta")]
        public async Task CP022_ConsultaDeComprobante_MuestraElDocumentoCorrectoSoloAlTitular()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "MEC");
            var duenio = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var otro = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, codigo, _) = await ReservaPagadaAsync(duenio, vuelo);
            var compra = await _fabrica.CompraDeAsync(reservaId);
            string factura = compra!.Comprobantes.First(c => c.Tipo == "FACTURA").Numero;

            Assert.Contains(factura, await duenio.HtmlAsync("/Comprobantes"));
            string documento = await duenio.HtmlAsync($"/Comprobantes/Ver/{compra.Id}?numero={factura}");
            Assert.Contains(factura, documento);
            Assert.Contains(codigo, documento);
            Assert.True(ClienteWeb.EsAccesoDenegado(await otro.GetAsync($"/Comprobantes/Ver/{compra.Id}?numero={factura}")));   // RF-033
        }

        [Fact]
        [Trait("Caso", "CP-023")]
        [Trait("Prioridad", "Alta")]
        public async Task CP023_Counter_ConsultaYAtiendeReservasDeClientes()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("GYE", "UIO");
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, _) = await cliente.ReservarAsync(vuelo.Id!, await _fabrica.AsientoLibreAsync(vuelo.Id!));
            string codigo = (await _fabrica.ReservaAsync(reservaId!)).CodigoReserva!;
            var counter = _fabrica.NuevoCliente();
            Assert.True(await counter.LoginAsync("counter1", "Counter123*"));

            Assert.Contains(codigo, await counter.HtmlAsync("/Counter?codigo=" + codigo));
            Assert.Equal(HttpStatusCode.OK, (await counter.GetAsync("/Reservas/Gestionar/" + reservaId)).StatusCode);
            var cancelar = await counter.PostFormAsync("/Reservas/Cancelar", new Dictionary<string, string>
            {
                ["id"] = reservaId!, ["motivo"] = "Asistencia en counter: el cliente lo solicita"
            });
            Assert.Equal(HttpStatusCode.Redirect, cancelar.StatusCode);
            Assert.Equal("CANCELADA", (await _fabrica.ReservaAsync(reservaId!)).Estado);
        }
    }
}

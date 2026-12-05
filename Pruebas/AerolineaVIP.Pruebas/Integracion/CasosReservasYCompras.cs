using System.Net;
using MoldeMVC_Core.Models;

namespace AerolineaVIP.Pruebas.Integracion
{
    // MOD-04 / MOD-05 / MOD-06 · Pasajeros, reservas, compras y pagos (CP-014 a CP-019 y CP-028)
    [Collection("Aerolinea")]
    public class CasosReservasYCompras
    {
        private readonly FabricaAerolinea _fabrica;

        public CasosReservasYCompras(FabricaAerolinea fabrica)
        {
            _fabrica = fabrica;
        }

        // Campos de la pantalla 9 (Datos de los pasajeros): nombres "[0].Campo" como los genera la vista
        private static Dictionary<string, string> CamposPasajero(string vueloId, int asiento, string cedula, string nombres)
        {
            return new Dictionary<string, string>
            {
                ["vuelos"] = vueloId,
                ["cantidad"] = "1",
                ["asientos"] = vueloId + "|" + asiento,
                ["[0].TipoDocumento.Codigo"] = "CEDULA",
                ["[0].NumeroDocumento"] = cedula,
                ["[0].Nombres"] = nombres,
                ["[0].Apellidos"] = "De Prueba",
                ["[0].FechaNacimiento"] = "1990-01-15"
            };
        }

        [Fact]
        [Trait("Caso", "CP-014")]
        [Trait("Prioridad", "Alta")]
        public async Task CP014_PasajeroSinNombres_InformaErrorYNoRegistra()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "GYE");
            int asiento = await _fabrica.AsientoLibreAsync(vuelo.Id!);
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);

            var respuesta = await cliente.PostFormAsync("/Reservas/Resumen", CamposPasajero(vuelo.Id!, asiento, DatosPrueba.Cedula(), ""));

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("Los nombres son obligatorios.", await ClienteWeb.TextoAsync(respuesta));
            Assert.Equal(0, await _fabrica.OcupacionDelAsientoAsync(vuelo.Id!, asiento));
        }

        [Fact]
        [Trait("Caso", "CP-015")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP015_FlujoCompleto_RegistraReservaPendienteIdentificable()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "GYE");
            int asiento = await _fabrica.AsientoLibreAsync(vuelo.Id!);
            string cedula = DatosPrueba.Cedula();
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);

            // Pantalla 8: mapa de asientos
            Assert.Contains("Selección de asientos", await cliente.HtmlAsync("/Reservas/SeleccionAsiento/" + vuelo.Id + "?pasajeros=1"));
            // Pantalla 9: datos del pasajero
            var paso9 = await cliente.PostFormAsync("/Reservas/DatosPasajeros", new Dictionary<string, string>
            {
                ["vuelos"] = vuelo.Id!, ["cantidad"] = "1", ["asientos"] = vuelo.Id + "|" + asiento
            });
            Assert.Contains("Datos de los pasajeros", await ClienteWeb.TextoAsync(paso9));
            // Pantalla 10: resumen
            var paso10 = await cliente.PostFormAsync("/Reservas/Resumen", CamposPasajero(vuelo.Id!, asiento, cedula, "Pasajero"));
            string resumen = await ClienteWeb.TextoAsync(paso10);
            Assert.Contains("Confirmar reserva", resumen);
            Assert.Contains("pasajeros[0].NumeroDocumento", resumen);
            // Confirmar
            var (reservaId, _) = await cliente.ReservarAsync(vuelo.Id!, asiento, cedula);

            Assert.NotNull(reservaId);
            var reserva = await _fabrica.ReservaAsync(reservaId!);
            Assert.Equal("PENDIENTE", reserva.Estado);
            Assert.StartsWith("RV", reserva.CodigoReserva);
            Assert.NotNull(reserva.FechaExpiracion);
            var asignacion = Assert.Single(await _fabrica.AsignacionesDeAsync(reservaId!));
            Assert.Equal(asiento, asignacion.NumeroAsiento);
            Assert.Equal("PENDIENTE", asignacion.Estado);
        }

        [Fact]
        [Trait("Caso", "CP-016")]
        [Trait("Prioridad", "Alta")]
        public async Task CP016_ConsultaDeReservas_SoloMuestraLasPropias()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "GYE");
            var duenio = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var otro = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, _) = await duenio.ReservarAsync(vuelo.Id!, await _fabrica.AsientoLibreAsync(vuelo.Id!));
            string codigo = (await _fabrica.ReservaAsync(reservaId!)).CodigoReserva!;

            Assert.Contains(codigo, await duenio.HtmlAsync("/Reservas/MisReservas"));
            Assert.DoesNotContain(codigo, await otro.HtmlAsync("/Reservas/MisReservas"));
            Assert.True(ClienteWeb.EsAccesoDenegado(await otro.GetAsync("/Reservas/Gestionar/" + reservaId)));
        }

        [Fact]
        [Trait("Caso", "CP-017")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP017_PagoAprobado_CompraYReservaQuedanConfirmadas()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "MEC");
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, _) = await cliente.ReservarAsync(vuelo.Id!, await _fabrica.AsientoLibreAsync(vuelo.Id!));

            var pago = await cliente.PagarAsync(reservaId!);

            Assert.Contains("/Compras/Confirmacion/", pago.Headers.Location!.ToString());
            Assert.Equal("CONFIRMADA", (await _fabrica.ReservaAsync(reservaId!)).Estado);
            var compra = await _fabrica.CompraDeAsync(reservaId!);
            Assert.NotNull(compra);
            Assert.True(compra!.EstaPagada);
            Assert.Equal(1, compra.Pagos.Count(p => p.Estado == "APROBADO"));
            Assert.Contains(compra.Comprobantes, c => c.Tipo == "FACTURA");
            Assert.All(await _fabrica.AsignacionesDeAsync(reservaId!), a => Assert.Equal("CONFIRMADA", a.Estado));
        }

        [Fact]
        [Trait("Caso", "CP-018")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP018_PagoRechazado_NoSePresentaComoPagado()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "MEC");
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, _) = await cliente.ReservarAsync(vuelo.Id!, await _fabrica.AsientoLibreAsync(vuelo.Id!));

            var pago = await cliente.PagarAsync(reservaId!, tarjeta: "4111111111110000");

            Assert.Contains("Pago rechazado", await cliente.SeguirAsync(pago));
            Assert.Equal("PENDIENTE", (await _fabrica.ReservaAsync(reservaId!)).Estado);
            var compra = await _fabrica.CompraDeAsync(reservaId!);
            Assert.False(compra!.EstaPagada);
            Assert.Equal("RECHAZADO", Assert.Single(compra.Pagos).Estado);
        }

        [Fact]
        [Trait("Caso", "CP-019")]
        [Trait("Prioridad", "Alta")]
        public async Task CP019_Cancelacion_LiberaAsientoYAnulaCompra()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("GYE", "UIO");
            int asiento = await _fabrica.AsientoLibreAsync(vuelo.Id!);
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, _) = await cliente.ReservarAsync(vuelo.Id!, asiento);
            await cliente.PagarAsync(reservaId!);

            var respuesta = await cliente.PostFormAsync("/Reservas/Cancelar", new Dictionary<string, string>
            {
                ["id"] = reservaId!,
                ["motivo"] = "Cambio de planes del pasajero (prueba)"
            });

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("CANCELADA", (await _fabrica.ReservaAsync(reservaId!)).Estado);
            Assert.All(await _fabrica.AsignacionesDeAsync(reservaId!), a => Assert.Equal("CANCELADA", a.Estado));
            Assert.Equal(0, await _fabrica.OcupacionDelAsientoAsync(vuelo.Id!, asiento));
            var compra = await _fabrica.CompraDeAsync(reservaId!);
            Assert.Equal("ANULADA", compra!.Estado);
            Assert.Contains(compra.Comprobantes, c => c.Tipo == "NOTA_CREDITO");
        }

        [Fact]
        [Trait("Caso", "CP-028")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP028_PagoRepetido_NoDuplicaElCobro()
        {
            var vuelo = await _fabrica.VueloFuturoAsync("UIO", "GYE");
            var cliente = await ClienteWeb.PasajeroNuevoAsync(_fabrica);
            var (reservaId, _) = await cliente.ReservarAsync(vuelo.Id!, await _fabrica.AsientoLibreAsync(vuelo.Id!));
            string clave = Guid.NewGuid().ToString();

            await cliente.PagarAsync(reservaId!, clave: clave);
            var repetido = await cliente.PagarAsync(reservaId!, clave: clave);

            Assert.Contains("/Compras/Confirmacion/", repetido.Headers.Location!.ToString());
            var compra = await _fabrica.CompraDeAsync(reservaId!);
            Assert.Single(compra!.Pagos);
            Assert.Equal(1, compra.Pagos.Count(p => p.Estado == "APROBADO"));
        }
    }
}

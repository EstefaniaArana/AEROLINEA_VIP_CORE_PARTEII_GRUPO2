using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;
using static AerolineaVIP.Pruebas.Unitarias.DatosUnitarios;

namespace AerolineaVIP.Pruebas.Unitarias
{
    // PRUEBAS UNITARIAS CONCEPTUALES (enunciado 13.3: PU-01 a PU-08).
    // Verifican de forma AISLADA las reglas de negocio que viven en las clases parciales de Models.
    // No necesitan SQL Server ni MongoDB.
    public class PruebasUnitariasReglas
    {
        // ---------------- PU-01 · Capacidad de aeronave ----------------
        [Fact]
        [Trait("Caso", "PU-01")]
        public void PU01_VueloConSieteOcupados_RechazaOctavoPasajero()
        {
            var vuelo = Vuelo(1, ProximoDia(2), Uio, Gye, "09:00:00", "10:00:00");
            var ocupadas = Enumerable.Range(1, 7).Select(n => Ocupa(vuelo.Id!, n)).ToList();
            MoldeMVC_Core.Models.Vuelo.CalcularOcupacion(new[] { vuelo }, ocupadas);

            Assert.Equal(7, vuelo.AsientosOcupados);
            Assert.Equal(0, vuelo.AsientosDisponibles);
            Assert.Equal("Sin asientos disponibles.", vuelo.MotivoNoVendible(1, Reloj.Ahora));
        }

        [Fact]
        [Trait("Caso", "PU-01")]
        public void PU01_QuedaUnAsiento_NoAlcanzaParaDosPasajeros()
        {
            var vuelo = Vuelo(2, ProximoDia(2), Uio, Gye, "09:00:00", "10:00:00");
            MoldeMVC_Core.Models.Vuelo.CalcularOcupacion(new[] { vuelo }, Enumerable.Range(1, 6).Select(n => Ocupa(vuelo.Id!, n)));

            Assert.NotNull(vuelo.MotivoNoVendible(2, Reloj.Ahora));
            Assert.Null(vuelo.MotivoNoVendible(1, Reloj.Ahora));
        }

        [Fact]
        [Trait("Caso", "PU-01")]
        public void PU01_AeronaveDeOchoAsientos_NoEsValida()
        {
            var aeronave = Aeronave(capacidad: 8);
            var errores = aeronave.Validate(new System.ComponentModel.DataAnnotations.ValidationContext(aeronave)).ToList();

            Assert.NotEmpty(errores);
            Assert.Equal(7, Aeronave(capacidad: 8).Asientos.Count);   // nunca se generan más de 7 asientos
        }

        // ---------------- PU-02 · Validación de itinerario (día de operación) ----------------
        [Fact]
        [Trait("Caso", "PU-02")]
        public void PU02_FechaLunesConFrecuenciaDeMartes_NoEsVueloValido()
        {
            var lunes = ProximoDia(1);
            var vuelo = Vuelo(3, lunes, Uio, Gye, "09:00:00", "10:00:00", frecuencia: 1);
            vuelo.Frecuencia.DiaSemana = 2;   // la frecuencia 1 opera los martes

            var errores = vuelo.ValidarProgramacion(RutaUioGye(), Aeronave(), new List<Vuelo>());

            Assert.Contains(errores, e => e.Contains("RT-02"));
        }

        [Fact]
        [Trait("Caso", "PU-02")]
        public void PU02_FechaMartesConFrecuenciaDeMartes_EsValido()
        {
            var vuelo = Vuelo(4, ProximoDia(2), Uio, Gye, "09:00:00", "10:00:00", frecuencia: 1);

            Assert.Empty(vuelo.ValidarProgramacion(RutaUioGye(), Aeronave(), new List<Vuelo>()));
        }

        // ---------------- PU-03 · Continuidad de tramos ----------------
        [Fact]
        [Trait("Caso", "PU-03")]
        public void PU03_DestinoNoCoincideConOrigenDelSiguiente_EsRechazado()
        {
            var domingo = ProximoDia(7);
            var tramos = new List<Vuelo>
            {
                Vuelo(5, domingo, Uio, Gye, "09:00:00", "10:00:00"),
                Vuelo(6, domingo, Uio, Mec, "11:00:00", "12:00:00")    // sale de UIO, pero el anterior llegó a GYE
            };

            Assert.NotEmpty(Itinerario.ValidarContinuidad(tramos));
        }

        [Fact]
        [Trait("Caso", "PU-03")]
        public void PU03_ConexionGalapagosConEscala_EsContinua()
        {
            var domingo = ProximoDia(7);
            var tramos = new List<Vuelo>
            {
                Vuelo(7, domingo, Uio, Gye, "09:00:00", "10:00:00"),
                Vuelo(8, domingo, Gye, Gps, "11:00:00", "13:00:00"),
                Vuelo(9, domingo, Gps, Gye, "15:00:00", "17:00:00"),
                Vuelo(10, domingo, Gye, Uio, "18:00:00", "19:00:00")
            };

            Assert.Empty(Itinerario.ValidarContinuidad(tramos));
        }

        [Fact]
        [Trait("Caso", "PU-03")]
        public void PU03_ConexionMenorA30Minutos_EsRechazada()
        {
            var domingo = ProximoDia(7);
            var tramos = new List<Vuelo>
            {
                Vuelo(11, domingo, Uio, Gye, "09:00:00", "10:00:00"),
                Vuelo(12, domingo, Gye, Gps, "10:10:00", "12:10:00")
            };

            Assert.NotEmpty(Itinerario.ValidarContinuidad(tramos));
        }

        // ---------------- PU-04 · Validación de asiento ----------------
        [Fact]
        [Trait("Caso", "PU-04")]
        public void PU04_AsientoOcupadoOInexistente_NoEstaLibre()
        {
            var vuelo = Vuelo(13, ProximoDia(2), Uio, Gye, "09:00:00", "10:00:00");
            var estados = new Dictionary<string, string> { ["PENDIENTE"] = "RESERVADO", ["CONFIRMADA"] = "OCUPADO" };
            vuelo.CalcularAsientos(Aeronave(), new[] { Ocupa(vuelo.Id!, 3), Ocupa(vuelo.Id!, 5, "PENDIENTE") }, estados);

            Assert.Equal(7, vuelo.Asientos.Count);
            Assert.DoesNotContain(vuelo.Asientos, a => a.NumeroAsiento == 8);
            Assert.False(vuelo.Asientos.First(a => a.NumeroAsiento == 3).Libre);
            Assert.Equal("OCUPADO", vuelo.Asientos.First(a => a.NumeroAsiento == 3).EstadoVisual);
            Assert.Equal("RESERVADO", vuelo.Asientos.First(a => a.NumeroAsiento == 5).EstadoVisual);
            Assert.True(vuelo.Asientos.First(a => a.NumeroAsiento == 1).Libre);
        }

        [Fact]
        [Trait("Caso", "PU-04")]
        public void PU04_SeleccionDeAsientos_IgnoraValoresNoValidos()
        {
            var elegidos = Asignacion.AsientosElegidos(new[] { "v1|2", "v1|2", "v1|abc", "v2|4", "v1|0", "v1|6" }, "v1");

            Assert.Equal(new List<int> { 2, 6 }, elegidos);
        }

        [Fact]
        [Trait("Caso", "PU-04")]
        public void PU04_DosReservasMismoAsiento_SoloGanaLaPrimera()
        {
            var primera = Ocupa("v1", 4, "PENDIENTE", "6a0009000000000000000010");
            var segunda = Ocupa("v1", 4, "PENDIENTE", "6a0009000000000000000020");
            var todas = new List<Asignacion> { primera, segunda };

            Assert.False(Asignacion.PierdeConcurrencia(new List<string> { primera.Id! }, todas));
            Assert.True(Asignacion.PierdeConcurrencia(new List<string> { segunda.Id! }, todas));
        }

        // ---------------- PU-05 · Estado de reserva ----------------
        [Theory]
        [Trait("Caso", "PU-05")]
        [InlineData("PENDIENTE", "CONFIRMADA", true)]
        [InlineData("PENDIENTE", "EXPIRADA", true)]
        [InlineData("CONFIRMADA", "CANCELADA", true)]
        [InlineData("CANCELADA", "CONFIRMADA", false)]
        [InlineData("EXPIRADA", "CONFIRMADA", false)]
        [InlineData("CONFIRMADA", "PENDIENTE", false)]
        public void PU05_TransicionesDeEstado(string actual, string nuevo, bool permitida)
        {
            var reserva = new Reserva { Estado = actual };

            Assert.Equal(permitida, reserva.PuedeCambiarA(nuevo));
        }

        [Fact]
        [Trait("Caso", "PU-05")]
        public void PU05_ReservaPendienteVencida_NoSePuedePagar()
        {
            var ahora = Reloj.Ahora;
            var reserva = Reserva.Nueva(99, "usuario", ahora.AddMinutes(-20));

            Assert.True(reserva.EstaVencida(ahora));
            Assert.False(reserva.PuedePagar(ahora));
            Assert.Equal("RV00000099", reserva.CodigoReserva);
        }

        // ---------------- PU-06 · Estado de pago ----------------
        [Fact]
        [Trait("Caso", "PU-06")]
        public void PU06_PagoRechazado_NoSePresentaComoPagado()
        {
            var compra = new Compra { IdSql = 50, Importe = 450, Estado = "PENDIENTE" };
            compra.RegistrarPago(1, "TARJETA_CREDITO", "4111111111110000", "TITULAR PRUEBA",
                Compra.SimularAprobacion("4111111111110000"), Reloj.Ahora, "RV00000050");

            Assert.False(compra.EstaPagada);
            Assert.Equal("PENDIENTE", compra.Estado);
            Assert.Equal("RECHAZADO", compra.Pagos.Single().Estado);
            Assert.Equal("0000", compra.Pagos.Single().UltimosCuatroDigitos);
        }

        [Fact]
        [Trait("Caso", "PU-06")]
        public void PU06_PagoAprobado_QuedaPagadoYSoloGuardaCuatroDigitos()
        {
            var compra = new Compra { IdSql = 51, Importe = 450, Estado = "PENDIENTE" };
            compra.RegistrarPago(2, "TARJETA_CREDITO", "4111 1111 1111 1111", "Titular", true, Reloj.Ahora, "RV00000051");
            compra.EmitirComprobantes(10, Reloj.Ahora);

            Assert.True(compra.EstaPagada);
            Assert.Equal("1111", compra.Pagos.Single().UltimosCuatroDigitos);
            Assert.Contains(compra.Comprobantes, c => c.Tipo == "FACTURA");
        }

        [Fact]
        [Trait("Caso", "PU-06")]
        public void PU06_MarcaQueNoCorrespondeAlNumero_EsRechazada()
        {
            var errores = Compra.ValidarTarjeta("TARJETA_CREDITO", "MASTERCARD", "4111111111111111", "Titular", "12/30", "123");

            Assert.Contains(errores, e => e.Contains("no corresponde a la marca"));
        }

        // ---------------- PU-07 · Permisos ----------------
        [Fact]
        [Trait("Caso", "PU-07")]
        public void PU07_Visitante_SoloPuedeRegistrarsePasajero()
        {
            var visitante = new ClaimsPrincipal(new ClaimsIdentity());

            Assert.Equal(new List<string> { RolesSistema.Pasajero }, RolesSistema.RolesQuePuedeAsignar(visitante));
        }

        [Fact]
        [Trait("Caso", "PU-07")]
        public void PU07_Administrador_NoPuedeAsignarRolesElevados()
        {
            var admin = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, RolesSistema.Administrador) }, "prueba"));
            var roles = RolesSistema.RolesQuePuedeAsignar(admin);

            Assert.DoesNotContain(RolesSistema.Superusuario, roles);
            Assert.DoesNotContain(RolesSistema.Administrador, roles);
        }

        [Theory]
        [Trait("Caso", "PU-07")]
        [InlineData(typeof(AdminController))]
        [InlineData(typeof(VueloController))]
        [InlineData(typeof(AeronaveController))]
        [InlineData(typeof(RolesController))]
        [InlineData(typeof(ReportesController))]
        [InlineData(typeof(UsuariosController))]
        public void PU07_ControladoresAdministrativos_ExigenRolAdministrativo(Type controlador)
        {
            var atributo = controlador.GetCustomAttribute<AuthorizeAttribute>();

            Assert.NotNull(atributo);
            Assert.Equal(RolesSistema.Admins, atributo!.Roles);
        }

        // ---------------- PU-08 · Validación de datos ----------------
        [Fact]
        [Trait("Caso", "PU-08")]
        public void PU08_PasajeroSinNombres_NoEsValido()
        {
            var pasajero = PasajeroValido();
            pasajero.Nombres = "";

            var errores = Validar(pasajero, typeof(PasajeroMetadata));

            Assert.Contains(errores, e => e.ErrorMessage == "Los nombres son obligatorios.");
        }

        [Fact]
        [Trait("Caso", "PU-08")]
        public void PU08_CedulaConDigitoVerificadorIncorrecto_NoEsValida()
        {
            var pasajero = PasajeroValido();
            pasajero.NumeroDocumento = "1710034066";

            var errores = Validar(pasajero, typeof(PasajeroMetadata));

            Assert.Contains(errores, e => e.ErrorMessage!.Contains("cédula"));
        }

        [Fact]
        [Trait("Caso", "PU-08")]
        public void PU08_PasajeroCompleto_EsValido()
        {
            Assert.Empty(Validar(PasajeroValido(), typeof(PasajeroMetadata)));
        }

        [Fact]
        [Trait("Caso", "PU-08")]
        public void PU08_PasajerosRepetidosEnLaReserva_SeDetectan()
        {
            Assert.True(Pasajero.HayDocumentosRepetidos(new[] { PasajeroValido(), PasajeroValido() }));
        }

        [Fact]
        [Trait("Caso", "PU-08")]
        public void PU08_AeropuertoConCodigoIataInvalido_NoEsValido()
        {
            var aeropuerto = new Aeropuerto { CodigoIATA = "quito", Nombre = "Mariscal Sucre", Localidad = "Quito" };

            Assert.NotEmpty(Validar(aeropuerto, typeof(AeropuertoMetadata)));
        }
    }
}

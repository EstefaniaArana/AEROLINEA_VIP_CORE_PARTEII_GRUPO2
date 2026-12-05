using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using MoldeMVC_Core.Models;

namespace AerolineaVIP.Pruebas.Integracion
{
    // MOD-01 / MOD-11 · Identidad y seguridad (CP-001 a CP-004)
    [Collection("Aerolinea")]
    public class CasosIdentidad
    {
        private readonly FabricaAerolinea _fabrica;

        public CasosIdentidad(FabricaAerolinea fabrica)
        {
            _fabrica = fabrica;
        }

        private async Task<(IdentityUser? Usuario, IList<string> Roles)> UsuarioAsync(string nombre)
        {
            using var scope = _fabrica.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var usuario = await userManager.FindByNameAsync(nombre);
            return (usuario, usuario == null ? new List<string>() : await userManager.GetRolesAsync(usuario));
        }

        [Fact]
        [Trait("Caso", "CP-001")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP001_RegistroValido_CreaCuentaConRolPasajero()
        {
            var cliente = _fabrica.NuevoCliente();

            var respuesta = await cliente.RegistrarAsync("cp001_cliente", "cp001@prueba.ec", "Cliente123*");

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            var (usuario, roles) = await UsuarioAsync("cp001_cliente");
            Assert.NotNull(usuario);
            Assert.Equal(new List<string> { RolesSistema.Pasajero }, roles.ToList());
            Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/Reservas/MisReservas")).StatusCode);   // queda con sesión
        }

        [Fact]
        [Trait("Caso", "CP-001")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP001_RegistroPublicoComoAdministrador_EsRechazadoEnElServidor()
        {
            var cliente = _fabrica.NuevoCliente();

            var respuesta = await cliente.RegistrarAsync("cp001_intruso", "intruso@prueba.ec", "Clave123*", RolesSistema.Administrador);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("No tiene permiso para registrar usuarios con ese rol", await ClienteWeb.TextoAsync(respuesta));
            Assert.Null((await UsuarioAsync("cp001_intruso")).Usuario);
        }

        [Theory]
        [Trait("Caso", "CP-002")]
        [Trait("Prioridad", "Crítica")]
        [InlineData("superadmin", "Super123*")]
        [InlineData("admin", "Admin123*")]
        [InlineData("counter1", "Counter123*")]
        [InlineData("pasajero1", "Pasajero123*")]
        public async Task CP002_InicioDeSesionValido_AccedeAlAreaAutorizada(string usuario, string clave)
        {
            var cliente = _fabrica.NuevoCliente();

            Assert.True(await cliente.LoginAsync(usuario, clave));
            Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/Reservas/MisReservas")).StatusCode);
        }

        [Fact]
        [Trait("Caso", "CP-003")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP003_ClaveIncorrecta_DeniegaSinRevelarInformacion()
        {
            var cliente = _fabrica.NuevoCliente();

            var respuesta = await cliente.LoginRespuestaAsync("pasajero1", "ClaveEquivocada1*");
            string html = await ClienteWeb.TextoAsync(respuesta);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("Usuario o contraseña incorrectos.", html);
            Assert.DoesNotContain("Exception", html);
            var protegida = await cliente.GetAsync("/Reservas/MisReservas");
            Assert.Contains("/Identity/Account/Login", protegida.Headers.Location!.ToString());
        }

        [Fact]
        [Trait("Caso", "CP-004")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP004_PasajeroEntraAFuncionAdministrativa_EsRechazado()
        {
            var cliente = _fabrica.NuevoCliente();
            await cliente.LoginAsync("pasajero1", "Pasajero123*");

            foreach (var url in new[] { "/Admin", "/Vuelo", "/Aeronave", "/Roles", "/Usuarios", "/Reportes", "/Counter" })
                Assert.True(ClienteWeb.EsAccesoDenegado(await cliente.GetAsync(url)), "El pasajero pudo abrir " + url);
        }

        [Fact]
        [Trait("Caso", "CP-004")]
        [Trait("Prioridad", "Crítica")]
        public async Task CP004_VisitanteSinSesion_EsEnviadoAlLogin()
        {
            var respuesta = await _fabrica.NuevoCliente().GetAsync("/Admin");

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Contains("/Identity/Account/Login", respuesta.Headers.Location!.ToString());
        }
    }
}

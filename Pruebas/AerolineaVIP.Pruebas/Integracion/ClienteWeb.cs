using System.Net;
using System.Text.RegularExpressions;
using MoldeMVC_Core.Models;

namespace AerolineaVIP.Pruebas.Integracion
{
    // NAVEGADOR DE PRUEBA: cada instancia tiene sus propias cookies (un usuario distinto).
    // Envía formularios como lo hace el navegador, incluido el token antiforgery.
    public class ClienteWeb
    {
        private static int _contador = 100;
        public HttpClient Http { get; }

        public ClienteWeb(HttpClient http)
        {
            Http = http;
        }

        public async Task<HttpResponseMessage> GetAsync(string url) => await Http.GetAsync(url);

        // HTML de la página ya decodificado (Razor codifica tildes y flechas: "&#xE1;" -> "á")
        public async Task<string> HtmlAsync(string url)
        {
            var respuesta = await Http.GetAsync(url);
            return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        }

        public static async Task<string> TextoAsync(HttpResponseMessage respuesta) =>
            WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        // Sigue una redirección y devuelve el HTML de destino (ahí se muestran los mensajes TempData)
        public async Task<string> SeguirAsync(HttpResponseMessage respuesta)
        {
            Assert.True(respuesta.StatusCode == HttpStatusCode.Redirect, "Se esperaba una redirección y llegó " + (int)respuesta.StatusCode);
            return await HtmlAsync(respuesta.Headers.Location!.ToString());
        }

        // Token antiforgery: lo trae cualquier página con un formulario POST (el de "Cerrar sesión" o el Login)
        public async Task<string> TokenAsync()
        {
            string html = await HtmlAsync("/Reservas/MisReservas");
            var token = BuscarToken(html) ?? BuscarToken(await HtmlAsync("/Identity/Account/Login"));
            Assert.True(token != null, "No se encontró el token antiforgery.");
            return token!;
        }

        public static string? BuscarToken(string html)
        {
            var m = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        public async Task<HttpResponseMessage> PostFormAsync(string url, IEnumerable<KeyValuePair<string, string>> campos)
        {
            var datos = campos.ToList();
            datos.Add(new KeyValuePair<string, string>("__RequestVerificationToken", await TokenAsync()));
            return await Http.PostAsync(url, new FormUrlEncodedContent(datos));
        }

        // ---------- Identidad ----------

        public async Task<bool> LoginAsync(string usuario, string clave)
        {
            var respuesta = await LoginRespuestaAsync(usuario, clave);
            return respuesta.StatusCode == HttpStatusCode.Redirect;
        }

        public async Task<HttpResponseMessage> LoginRespuestaAsync(string usuario, string clave)
        {
            string token = BuscarToken(await HtmlAsync("/Identity/Account/Login"))!;
            return await Http.PostAsync("/Identity/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.UserName"] = usuario,
                ["Input.Password"] = clave,
                ["Input.RememberMe"] = "false",
                ["__RequestVerificationToken"] = token
            }));
        }

        public async Task<HttpResponseMessage> RegistrarAsync(string usuario, string correo, string clave, string rol = RolesSistema.Pasajero)
        {
            string token = BuscarToken(await HtmlAsync("/Identity/Account/Register"))!;
            return await Http.PostAsync("/Identity/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.UserName"] = usuario,
                ["Input.Email"] = correo,
                ["Input.Password"] = clave,
                ["Input.ConfirmPassword"] = clave,
                ["Input.Rol"] = rol,
                ["__RequestVerificationToken"] = token
            }));
        }

        // Crea y deja con sesión iniciada un cliente nuevo (rol Pasajero)
        public static async Task<ClienteWeb> PasajeroNuevoAsync(FabricaAerolinea fabrica)
        {
            var cliente = fabrica.NuevoCliente();
            int n = Interlocked.Increment(ref _contador);
            var respuesta = await cliente.RegistrarAsync("cliente_prueba" + n, "cliente" + n + "@prueba.ec", "Cliente123*");
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            return cliente;
        }

        // ---------- Flujo de reserva y compra ----------

        // Campos del formulario de confirmación (lo que envía la pantalla 10)
        public static List<KeyValuePair<string, string>> CamposReserva(string vueloId, int asiento, string cedula, string accion = "pagar", bool acepta = true)
        {
            return new List<KeyValuePair<string, string>>
            {
                new("vuelos", vueloId),
                new("cantidad", "1"),
                new("asientos", vueloId + "|" + asiento),
                new("pasajeros[0].TipoDocumento.Codigo", "CEDULA"),
                new("pasajeros[0].NumeroDocumento", cedula),
                new("pasajeros[0].Nombres", "Pasajero"),
                new("pasajeros[0].Apellidos", "De Prueba"),
                new("pasajeros[0].FechaNacimiento", "1990-01-15"),
                new("pasajeros[0].Correo", "pasajero@prueba.ec"),
                new("pasajeros[0].Telefono", "0991234567"),
                new("acepta", acepta ? "true" : "false"),
                new("accion", accion)
            };
        }

        // Confirma una reserva de 1 pasajero y devuelve su Id (o null si el sistema la rechazó)
        public async Task<(string? ReservaId, HttpResponseMessage Respuesta)> ReservarAsync(string vueloId, int asiento, string? cedula = null)
        {
            var respuesta = await PostFormAsync("/Reservas/Confirmar", CamposReserva(vueloId, asiento, cedula ?? DatosPrueba.Cedula()));
            string? destino = respuesta.Headers.Location?.ToString();
            if (respuesta.StatusCode == HttpStatusCode.Redirect && destino != null && destino.Contains("/Compras/"))
                return (destino.TrimEnd('/').Split('/').Last().Split('?')[0], respuesta);
            return (null, respuesta);
        }

        public async Task<HttpResponseMessage> PagarAsync(string reservaId, string tarjeta = "4111111111111111", string marca = "VISA", string? clave = null)
        {
            return await PostFormAsync("/Compras/Pagar", new Dictionary<string, string>
            {
                ["id"] = reservaId,
                ["clave"] = clave ?? Guid.NewGuid().ToString(),
                ["metodoPago"] = "TARJETA_CREDITO",
                ["marcaTarjeta"] = marca,
                ["numeroTarjeta"] = tarjeta,
                ["nombreTitular"] = "Titular De Prueba",
                ["vencimiento"] = "12/30",
                ["cvv"] = "123"
            });
        }

        public static bool EsAccesoDenegado(HttpResponseMessage respuesta) =>
            respuesta.StatusCode == HttpStatusCode.Forbidden
            || (respuesta.StatusCode == HttpStatusCode.Redirect && respuesta.Headers.Location!.ToString().Contains("AccessDenied"));
    }

    // Datos ficticios válidos
    public static class DatosPrueba
    {
        private static int _secuencia = 1000;

        // Genera una cédula ecuatoriana válida distinta cada vez (provincia 17 + dígito verificador módulo 10)
        public static string Cedula()
        {
            int n = Interlocked.Increment(ref _secuencia);
            string base9 = "17" + (n % 10000000).ToString("0000000");
            int suma = 0;
            for (int i = 0; i < 9; i++)
            {
                int d = (base9[i] - '0') * (i % 2 == 0 ? 2 : 1);
                suma += d > 9 ? d - 9 : d;
            }
            return base9 + ((10 - suma % 10) % 10);
        }
    }
}

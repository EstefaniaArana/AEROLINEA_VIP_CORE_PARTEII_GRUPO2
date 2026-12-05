using System.Text.RegularExpressions;

namespace AerolineaVIP.Pruebas.Integracion
{
    // RNF-009 / RNF-017 · Diseño adaptable y accesibilidad básica (CP-029 y CP-030).
    // Revisan el HTML generado; la revisión visual en escritorio, tablet y móvil se documenta con capturas.
    [Collection("Aerolinea")]
    public class CasosInterfaz
    {
        private readonly FabricaAerolinea _fabrica;

        public CasosInterfaz(FabricaAerolinea fabrica)
        {
            _fabrica = fabrica;
        }

        [Theory]
        [Trait("Caso", "CP-029")]
        [Trait("Prioridad", "Alta")]
        [InlineData("/")]
        [InlineData("/Vuelos/Buscar")]
        [InlineData("/Identity/Account/Login")]
        public async Task CP029_PaginasPrincipales_SonAdaptables(string url)
        {
            string html = await _fabrica.NuevoCliente().HtmlAsync(url);

            Assert.Contains("name=\"viewport\" content=\"width=device-width, initial-scale=1.0\"", html);
            Assert.Contains("bootstrap.min.css", html);
            Assert.Contains("navbar-toggler", html);   // menú compacto en tablet y móvil
            Assert.Matches("col-(sm|md|lg)-", html);    // rejilla que se reorganiza
        }

        [Theory]
        [Trait("Caso", "CP-030")]
        [Trait("Prioridad", "Media")]
        [InlineData("/")]
        [InlineData("/Identity/Account/Login")]
        [InlineData("/Identity/Account/Register")]
        public async Task CP030_Controles_TienenEtiquetaAsociada(string url)
        {
            string html = await _fabrica.NuevoCliente().HtmlAsync(url);

            Assert.Contains("<html lang=\"es\">", html);
            var controles = Regex.Matches(html, "<(input|select|textarea)\\b[^>]*>")
                .Select(m => m.Value)
                .Where(c => !c.Contains("type=\"hidden\"") && !c.Contains("type=\"submit\"") && !c.Contains("type=\"button\""))
                .ToList();
            Assert.NotEmpty(controles);
            foreach (var control in controles)
            {
                var id = Regex.Match(control, "\\bid=\"([^\"]+)\"").Groups[1].Value;
                Assert.False(string.IsNullOrEmpty(id), "Control sin id: " + control);
                Assert.True(html.Contains("for=\"" + id + "\"") || control.Contains("aria-label"), "Control sin etiqueta: " + id);
            }
        }
    }
}

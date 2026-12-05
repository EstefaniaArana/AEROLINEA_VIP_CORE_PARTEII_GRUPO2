using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // [MetadataType]: clase parcial de validaciones (Data Annotations), como pide la guía.
    // [ModelMetadataType]: el equivalente que ASP.NET Core MVC lee al validar (ModelState).
    [MetadataType(typeof(VueloMetadata))]
    [ModelMetadataType(typeof(VueloMetadata))]
    public partial class Vuelo
    {
    }

    public class VueloMetadata
    {
        [Required(ErrorMessage = "La fecha de operación es obligatoria.")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
        [Display(Name = "Fecha de operación")]
        public DateTime FechaOperacion { get; set; }

        [Required(ErrorMessage = "El estado es obligatorio.")]
        [Display(Name = "Estado")]
        public string Estado { get; set; } = "";
    }
}

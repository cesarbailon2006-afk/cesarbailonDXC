namespace ProyectoExcel.Models
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// DTO de salida del endpoint Python <c>/extraer-entidades-lote</c>.
    /// La API NLP devuelve, por cada comentario, la empresa detectada y la
    /// descripcion residual. C# cruza estos campos con las reglas de
    /// <c>ReglasComentario</c> en <see cref="Services.Validador_solicitud"/>.
    /// </summary>
    public class ExtraccionResultado
    {
        [JsonPropertyName("empresa")]
        public string? Empresa { get; set; }

        [JsonPropertyName("comentario")]
        public string? Comentario { get; set; }

        [JsonPropertyName("codigo")]
        public string? Codigo { get; set; }
    }
}

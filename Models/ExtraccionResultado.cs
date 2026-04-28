namespace ProyectoExcel.Models
{
    using System.Text.Json.Serialization;

    public class ExtraccionResultado
    {
        [JsonPropertyName("empresa")]
        public string? Empresa { get; set; }

        [JsonPropertyName("comentario")]
        public string? Comentario { get; set; }
    }
}

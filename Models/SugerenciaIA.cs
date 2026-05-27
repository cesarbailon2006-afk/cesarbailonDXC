using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ProyectoExcel.Models;

/// <summary>
/// DTOs del contrato con el microservicio Asistente IA (Python/FastAPI).
/// Equivalente a app/schemas.py del microservicio. Si se toca un nombre alli,
/// hay que tocarlo aqui tambien.
/// </summary>
public class SugerenciaRequest
{
    [JsonPropertyName("solicitudId")]
    public int SolicitudId { get; set; }

    [JsonPropertyName("campo")]
    public string Campo { get; set; } = string.Empty;

    [JsonPropertyName("valorActual")]
    public string ValorActual { get; set; } = string.Empty;

    [JsonPropertyName("reglaViolada")]
    public string ReglaViolada { get; set; } = string.Empty;

    [JsonPropertyName("contextoFila")]
    public Dictionary<string, string> ContextoFila { get; set; } = new();
}

public class Alternativa
{
    [JsonPropertyName("valor")]
    public string Valor { get; set; } = string.Empty;

    [JsonPropertyName("confianza")]
    public double Confianza { get; set; }
}

public class Sugerencia
{
    [JsonPropertyName("campo")]
    public string Campo { get; set; } = string.Empty;

    [JsonPropertyName("valorPropuesto")]
    public string ValorPropuesto { get; set; } = string.Empty;

    [JsonPropertyName("confianza")]
    public double Confianza { get; set; }

    [JsonPropertyName("metodo")]
    public string Metodo { get; set; } = string.Empty;
}

public class SugerenciaResponse
{
    [JsonPropertyName("diagnostico")]
    public string Diagnostico { get; set; } = string.Empty;

    [JsonPropertyName("explicacion")]
    public string Explicacion { get; set; } = string.Empty;

    [JsonPropertyName("sugerencia")]
    public Sugerencia? Sugerencia { get; set; }

    [JsonPropertyName("alternativas")]
    public List<Alternativa> Alternativas { get; set; } = new();

    [JsonPropertyName("fuentes")]
    public List<string> Fuentes { get; set; } = new();

    [JsonPropertyName("procesadoMs")]
    public int? ProcesadoMs { get; set; }
}

namespace ProyectoExcel.Models;

/// <summary>
/// Representa una regla de validacion almacenada en la tabla ReglasValidacion de la BD.
/// Cada regla define un tipo de validacion, el campo a validar, y parametros opcionales.
/// </summary>
public class ReglaValidacion
{
    public int IdRegla { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Campo { get; set; } = string.Empty;
    public string Tabla { get; set; } = string.Empty;
    public string Severidad { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string TipoValidacion { get; set; } = string.Empty;
    public string CampoRuta { get; set; } = string.Empty;
    public string? Parametro1 { get; set; }
    public string? Parametro2 { get; set; }
    public bool Activa { get; set; } = true;
    public int Orden { get; set; }
}

namespace ProyectoExcel.Models;

/// <summary>
/// Representa una regla de validacion del campo CommentsNotes
/// almacenada en la tabla ReglasComentario de la BD.
/// </summary>
public class ReglaComentario
{
    public int IdReglaComentario { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Campo { get; set; } = string.Empty;
    public string Tabla { get; set; } = string.Empty;
    public string Severidad { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string TipoValidacion { get; set; } = string.Empty;
    public string? Parametro1 { get; set; }
    public string? Parametro2 { get; set; }
    public bool Activa { get; set; } = true;
    public int Orden { get; set; }
    public string categoria { get; set; }
}

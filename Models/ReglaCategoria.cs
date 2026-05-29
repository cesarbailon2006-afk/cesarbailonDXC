namespace ProyectoExcel.Models;

/// <summary>
/// Representa una regla de validacion contextual que se aplica
/// segun la categoria del subtipo (ON_CALL, INTERVENCION, SERV_TIME, etc.).
/// Almacenada en la tabla ReglasCategoria de Azure SQL.
/// </summary>
public class ReglaCategoria
{
    public int IdReglaCategoria { get; set; }
    public string Codigo { get; set; } = string.Empty;   // Ej: "CAT-001"
    public string Categoria { get; set; } = string.Empty;
    public string TipoValidacion { get; set; } = string.Empty;
    public string Severidad { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string? Parametro1 { get; set; }
    public string? Parametro2 { get; set; }
    public string? AplicaATurno { get; set; }       // NULL=todos, DIA=solo dia, NOCHE=solo noche
    public bool Activa { get; set; } = true;
    public int Orden { get; set; }
}

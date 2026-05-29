namespace ProyectoExcel.Models;

/// <summary>
/// Representa un Request Subtype valido del catalogo GTOR,
/// almacenado en la tabla SubtiposValidos de Azure SQL.
/// Incluye clasificacion por categoria, turno y tipo de dia.
/// </summary>
public class SubtipoValido
{
    public int IdSubtipo { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string? Categoria { get; set; }          // ON_CALL, INTERVENCION, SERV_TIME, HORAS_EXTRA, etc.
    public string? Turno { get; set; }              // DIA, NOCHE, o null
    public bool EsFestivo { get; set; }
    public bool EsFinDeSemana { get; set; }
    public bool Activo { get; set; } = true;
    public DateTime FechaAlta { get; set; }
    public DateTime? FechaBaja { get; set; }
}

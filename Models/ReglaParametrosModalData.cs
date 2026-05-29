using ProyectoExcel.Services;

namespace ProyectoExcel.Models;

/// <summary>
/// Datos planos para el partial _ModalParametros. Permite reusar el mismo
/// modal de edicion entre reglas generales, de categoria y de comentarios.
/// </summary>
public class ReglaParametrosModalData
{
    public string ModalId { get; set; } = string.Empty;
    public int IdRegla { get; set; }
    public string ReglaTipoData { get; set; } = string.Empty;  // general | categoria | comentario
    public string Codigo { get; set; } = string.Empty;
    public string TipoValidacion { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string? Parametro1 { get; set; }
    public string? Parametro2 { get; set; }
    public TipoReglaInfo Info { get; set; } = new();
    public string ActionUrl { get; set; } = string.Empty;
    public string? ExtraHiddenName { get; set; }
    public string? ExtraHiddenValue { get; set; }
}

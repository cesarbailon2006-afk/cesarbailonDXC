using ProyectoExcel.Services;

namespace ProyectoExcel.Models;

/// <summary>
/// ViewModel para la pantalla de administracion de reglas.
/// Agrupa las 3 familias de reglas + auditoria reciente para una sola pagina con pestanas.
/// </summary>
public class ReglasAdminViewModel
{
    public List<ReglaValidacion> Generales { get; set; } = new();
    public List<ReglaCategoria> Categoria { get; set; } = new();
    public List<ReglaComentario> Comentarios { get; set; } = new();
    public List<ReglaAuditoria> Auditoria { get; set; } = new();

    /// <summary>
    /// Resultado del ultimo chequeo oportunista de reglas zombie (cacheado
    /// 24h en el controller). Se usa para pintar un banner si hay zombies.
    /// </summary>
    public ReglasZombiesViewModel Zombies { get; set; } = new();

    /// <summary>
    /// Valores admitidos en el selector de severidad.
    /// </summary>
    public static readonly string[] SeveridadesDisponibles =
        new[] { "ERROR", "WARNING" };

    /// <summary>Tipos de validacion disponibles para reglas generales (para el select de alta).</summary>
    public IEnumerable<string> TiposGenerales => TipoReglaMetadata.TiposGenerales;

    /// <summary>Tipos de validacion disponibles para reglas de categoria.</summary>
    public IEnumerable<string> TiposCategoria => TipoReglaMetadata.TiposCategoria;

    /// <summary>Tipos de validacion disponibles para reglas de comentarios.</summary>
    public IEnumerable<string> TiposComentario => TipoReglaMetadata.TiposComentario;

    /// <summary>Categorias ya existentes, extraidas de las reglas cargadas (para el autocompletado al crear).</summary>
    public IEnumerable<string> CategoriasExistentes =>
        Categoria.Select(c => c.Categoria).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c);

    /// <summary>Turnos disponibles para reglas de categoria.</summary>
    public static readonly string[] TurnosDisponibles =
        new[] { "", "DIA", "NOCHE" };
}

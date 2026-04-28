using ProyectoExcel.Services;

namespace ProyectoExcel.Models;

/// <summary>
/// ViewModel para la pantalla de administracion de reglas.
/// Agrupa las 3 familias de reglas + auditoria reciente + prefijos de empresa
/// para mostrarlas en una sola pagina con pestanas.
/// </summary>
public class ReglasAdminViewModel
{
    public List<ReglaValidacion> Generales { get; set; } = new();
    public List<ReglaCategoria> Categoria { get; set; } = new();
    public List<ReglaComentario> Comentarios { get; set; } = new();

    // === De Lira_pruebas: prefijos WBS para cross-check de empresa ===
    public List<PrefijoEmpresa> Prefijos { get; set; } = new();

    // === De Osman: auditoria reciente + chequeo de zombies ===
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

    /// <summary>
    /// Paises soportados para prefijos WBS. Se sincroniza con el regex del validador
    /// y con las opciones del seed SQL.
    /// </summary>
    public static readonly string[] PaisesDisponibles = new[] { "ES", "PT" };

    /// <summary>Tipos de validacion disponibles para reglas generales (para el select de alta).</summary>
    public IEnumerable<string> TiposGenerales => TipoReglaMetadata.TiposGenerales;

    /// <summary>Tipos de validacion disponibles para reglas de categoria.</summary>
    public IEnumerable<string> TiposCategoria => TipoReglaMetadata.TiposCategoria;

    /// <summary>Tipos de validacion disponibles para reglas de comentarios.</summary>
    public IEnumerable<string> TiposComentario => TipoReglaMetadata.TiposComentario;

    /// <summary>
    /// Tipos generales agrupados por categoria, listos para renderizar el
    /// dropdown del modal con &lt;optgroup&gt; (mas amigable para el manager).
    /// </summary>
    public IEnumerable<IGrouping<string, TipoReglaInfo>> TiposGeneralesAgrupados =>
        TipoReglaMetadata.TiposGeneralesAgrupados;

    public IEnumerable<IGrouping<string, TipoReglaInfo>> TiposCategoriaAgrupados =>
        TipoReglaMetadata.TiposCategoriaAgrupados;

    public IEnumerable<IGrouping<string, TipoReglaInfo>> TiposComentarioAgrupados =>
        TipoReglaMetadata.TiposComentarioAgrupados;

    /// <summary>
    /// Lista de CampoRuta validos del modelo Solicitud, para el datalist
    /// del campo CampoRuta en el modal de creacion de reglas generales.
    /// Espejo de Validador_solicitud.ObtenerValor.
    /// </summary>
    public IReadOnlyList<CampoRutaInfo> CamposRutaDisponibles => CampoRutaCatalog.Disponibles;

    /// <summary>Categorias ya existentes, extraidas de las reglas cargadas (para el autocompletado al crear).</summary>
    public IEnumerable<string> CategoriasExistentes =>
        Categoria.Select(c => c.Categoria).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c);

    /// <summary>Turnos disponibles para reglas de categoria.</summary>
    public static readonly string[] TurnosDisponibles =
        new[] { "", "DIA", "NOCHE" };
}

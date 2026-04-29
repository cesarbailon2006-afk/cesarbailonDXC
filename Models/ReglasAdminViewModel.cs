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

    /// <summary>
    /// Mapa Categoria -> lista de subtipos (codigos GTOR) que pertenecen a
    /// esa categoria, segun la tabla SubtiposValidos. Se usa en el wizard
    /// guiado de creacion de reglas por categoria para mostrar al manager
    /// que subtipos van a verse afectados por la regla que esta creando.
    ///
    /// La regla se sigue almacenando por categoria (no por subtipo), pero
    /// el preview ayuda al manager a confirmar visualmente que esta
    /// eligiendo bien.
    /// </summary>
    public Dictionary<string, List<SubtipoValido>> SubtiposPorCategoria { get; set; } = new();

    /// <summary>
    /// Categorias ofrecidas en el wizard: union de las que ya tienen reglas
    /// + las que existen como agrupacion en SubtiposValidos. Asi el manager
    /// puede crear reglas para una categoria que aun no tenia ninguna pero
    /// si tiene subtipos catalogados.
    /// </summary>
    public IEnumerable<string> CategoriasParaWizard =>
        SubtiposPorCategoria.Keys
            .Union(CategoriasExistentes, StringComparer.OrdinalIgnoreCase)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase);

    /// <summary>Turnos disponibles para reglas de categoria.</summary>
    public static readonly string[] TurnosDisponibles =
        new[] { "", "DIA", "NOCHE" };

    // =========================================================================
    // SUGERENCIAS DE CODIGO PARA EL FORMULARIO DE CREACION
    // -------------------------------------------------------------------------
    // Se calculan al render leyendo las reglas ya cargadas. Si el manager no
    // escribe codigo al crear, el backend pone uno automatico con esta misma
    // formula (al servidor llega el "real-time" del momento de la insercion,
    // asi que nunca colisiona aunque dos managers crean a la vez).
    // =========================================================================

    /// <summary>Codigo sugerido para una nueva regla general OBLIGATORIA (OBL-NNN).</summary>
    public string ProximoCodigoOblSugerido =>
        TipoReglaMetadata.SugerirSiguienteCodigo("OBL", Generales.Select(r => (string?)r.Codigo));

    /// <summary>Codigo sugerido para una nueva regla general de FORMATO (FMT-NNN).</summary>
    public string ProximoCodigoFmtSugerido =>
        TipoReglaMetadata.SugerirSiguienteCodigo("FMT", Generales.Select(r => (string?)r.Codigo));

    /// <summary>Codigo sugerido para una nueva regla por categoria (CAT-NNN).</summary>
    public string ProximoCodigoCatSugerido =>
        TipoReglaMetadata.SugerirSiguienteCodigo(
            TipoReglaMetadata.PrefijoCodigoCategoria,
            Categoria.Select(r => (string?)r.Codigo));
}

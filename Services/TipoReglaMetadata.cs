namespace ProyectoExcel.Services;

/// <summary>
/// Clasifica que tan seguro es que un manager edite los parametros de una regla.
/// </summary>
public enum NivelSeguridadEdicion
{
    /// <summary>Valores numericos simples o listas planas. Editar es rutinario.</summary>
    Seguro,

    /// <summary>Sintaxis estricta (HH:mm, nombres de enum, regex simple). Un error deja la regla inutilizada.</summary>
    Precaucion,

    /// <summary>Referencia a un nombre interno del modelo o un patron complejo. Normalmente no deberia tocarse.</summary>
    Peligroso
}

/// <summary>
/// Describe como interpretar los parametros de un tipo de regla concreto:
/// si los usa, que significan, que placeholder sugerir, y que tan riesgoso
/// es editarlos desde la UI.
/// </summary>
/// <summary>
/// Opcion predefinida para un parametro. Cuando un tipo de regla tiene
/// opciones cerradas (ej. dias de la semana), la UI renderiza un
/// <c>&lt;select&gt;</c> con estas opciones en lugar de un input libre.
/// </summary>
/// <param name="Valor">Lo que se guarda en BD (ej. "1").</param>
/// <param name="Etiqueta">Lo que ve el usuario (ej. "Lunes (Monday)").</param>
public record OpcionParametro(string Valor, string Etiqueta);

public class TipoReglaInfo
{
    public string TipoValidacion { get; init; } = string.Empty;
    public bool UsaParametro1 { get; init; }
    public bool UsaParametro2 { get; init; }
    public string EtiquetaP1 { get; init; } = "Parametro 1";
    public string EtiquetaP2 { get; init; } = "Parametro 2";
    public string PlaceholderP1 { get; init; } = "(vacio = sin parametro)";
    public string PlaceholderP2 { get; init; } = "(vacio = sin parametro)";
    public NivelSeguridadEdicion Nivel { get; init; } = NivelSeguridadEdicion.Seguro;
    public string? Advertencia { get; init; }

    /// <summary>
    /// Si se define, el Parametro 1 se renderiza como dropdown con estas
    /// opciones en lugar de un input de texto libre. Util para parametros
    /// enumerados (dias de semana, enums, valores discretos).
    /// </summary>
    public IReadOnlyList<OpcionParametro>? OpcionesP1 { get; init; }

    /// <summary>Idem para Parametro 2.</summary>
    public IReadOnlyList<OpcionParametro>? OpcionesP2 { get; init; }

    /// <summary>
    /// Si es true, TODAS las reglas de este tipo quedan bloqueadas en la UI:
    /// no se puede activar/desactivar, cambiar severidad ni editar parametros.
    /// Usar para tipos que expresan invariantes de negocio fundamentales.
    /// </summary>
    public bool SoloLectura { get; init; }

    public bool UsaAlgunParametro => UsaParametro1 || UsaParametro2;
    public bool EsEdicionRiesgosa => Nivel != NivelSeguridadEdicion.Seguro;
    public bool TieneOpcionesP1 => OpcionesP1 != null && OpcionesP1.Count > 0;
    public bool TieneOpcionesP2 => OpcionesP2 != null && OpcionesP2.Count > 0;
}

/// <summary>
/// Registro estatico de metadatos por tipo de regla. Se consulta desde
/// la vista para decidir como renderizar el modal de edicion y el boton,
/// y desde el controller para normalizar los parametros en el POST.
/// Si un tipo no esta registrado, se asume que no usa parametros (modo seguro).
/// </summary>
public static class TipoReglaMetadata
{
    private static readonly TipoReglaInfo Vacio = new();

    // =========================================================
    // REGLAS GENERALES (tabla ReglasValidacion)
    // =========================================================

    private static readonly Dictionary<string, TipoReglaInfo> Generales = new(StringComparer.OrdinalIgnoreCase)
    {
        ["OBLIGATORIO_ENTERO"] = new() { TipoValidacion = "OBLIGATORIO_ENTERO" },
        ["OBLIGATORIO_TEXTO"] = new() { TipoValidacion = "OBLIGATORIO_TEXTO" },
        ["OBLIGATORIO_FECHA"] = new() { TipoValidacion = "OBLIGATORIO_FECHA" },
        ["FORMATO_EMAIL"] = new() { TipoValidacion = "FORMATO_EMAIL" },
        ["FORMATO_ENTERO_POSITIVO"] = new() { TipoValidacion = "FORMATO_ENTERO_POSITIVO" },
        ["FORMATO_DECIMAL_NEGATIVO"] = new() { TipoValidacion = "FORMATO_DECIMAL_NEGATIVO" },
        ["FORMATO_DECIMAL_POSITIVO"] = new() { TipoValidacion = "FORMATO_DECIMAL_POSITIVO" },
        ["FORMATO_SOLO_DIGITOS"] = new() { TipoValidacion = "FORMATO_SOLO_DIGITOS" },
        ["FORMATO_CONTIENE_ESPACIO"] = new() { TipoValidacion = "FORMATO_CONTIENE_ESPACIO" },
        ["FORMATO_FECHA_FUTURA"] = new() { TipoValidacion = "FORMATO_FECHA_FUTURA" },
        ["SUBTIPO_VALIDO"] = new() { TipoValidacion = "SUBTIPO_VALIDO" },

        ["FORMATO_RANGO_MAX"] = new()
        {
            TipoValidacion = "FORMATO_RANGO_MAX",
            UsaParametro1 = true,
            EtiquetaP1 = "Valor maximo",
            PlaceholderP1 = "Ej: 24"
        },

        ["FORMATO_LONGITUD_MAX"] = new()
        {
            TipoValidacion = "FORMATO_LONGITUD_MAX",
            UsaParametro1 = true,
            EtiquetaP1 = "Longitud maxima (caracteres)",
            PlaceholderP1 = "Ej: 250"
        },

        ["FORMATO_FECHA_FUTURA_DIAS"] = new()
        {
            TipoValidacion = "FORMATO_FECHA_FUTURA_DIAS",
            UsaParametro1 = true,
            EtiquetaP1 = "Dias maximos en el futuro",
            PlaceholderP1 = "Ej: 30"
        },

        ["FORMATO_FECHA_MINIMA"] = new()
        {
            TipoValidacion = "FORMATO_FECHA_MINIMA",
            UsaParametro1 = true,
            EtiquetaP1 = "Fecha minima",
            PlaceholderP1 = "YYYY-MM-DD",
            Nivel = NivelSeguridadEdicion.Precaucion,
            Advertencia = "Usa formato ISO (YYYY-MM-DD). Un formato invalido deja pasar todas las fechas sin validar."
        },

        ["FORMATO_MULTIPLO"] = new()
        {
            TipoValidacion = "FORMATO_MULTIPLO",
            UsaParametro1 = true,
            EtiquetaP1 = "Multiplo",
            PlaceholderP1 = "Ej: 0.5"
        },

        ["FORMATO_ESTADO_VALIDO"] = new()
        {
            TipoValidacion = "FORMATO_ESTADO_VALIDO",
            UsaParametro1 = true,
            EtiquetaP1 = "Valores validos (separados por | )",
            PlaceholderP1 = "APPROVED|REJECTED|PENDING"
        },

        ["FORMATO_VALOR_IGUAL"] = new()
        {
            TipoValidacion = "FORMATO_VALOR_IGUAL",
            UsaParametro1 = true,
            EtiquetaP1 = "Valor a comparar",
            PlaceholderP1 = "Ej: SUBMITTED"
        },

        ["FORMATO_FECHA_ANTERIOR_A_CAMPO"] = new()
        {
            TipoValidacion = "FORMATO_FECHA_ANTERIOR_A_CAMPO",
            UsaParametro1 = true,
            EtiquetaP1 = "Campo de referencia (CampoRuta exacto)",
            PlaceholderP1 = "detalles.FechaFin",
            Nivel = NivelSeguridadEdicion.Peligroso,
            Advertencia = "Este parametro es un nombre interno del modelo de Solicitud. Si lo cambias a un campo que no existe, la regla quedara deshabilitada en silencio."
        },

        ["FORMATO_REGEX"] = new()
        {
            TipoValidacion = "FORMATO_REGEX",
            UsaParametro1 = true,
            EtiquetaP1 = "Patron (regex)",
            PlaceholderP1 = "^[A-Z]{3}-\\d+$",
            Nivel = NivelSeguridadEdicion.Peligroso,
            Advertencia = "Una regex mal formada puede dejar pasar datos invalidos o bloquear entradas validas. Prueba el patron en regex101 antes de guardar."
        },

        // Tipo generico parametrizable. Cubre la mayoria de los casos nuevos
        // (=, !=, >, <, >=, <=, IN, STARTSWITH, CONTAINS) sin requerir un tipo
        // dedicado nuevo y un cambio en el switch del Validador. La regla
        // DISPARA cuando la condicion se cumple: describe el caso de error.
        // Ej: para "AmountInHours no debe superar 12", configurar:
        //   CampoRuta  = detalles.AmountInHours
        //   Operador   = MAYOR
        //   Valor      = 12
        ["COMPARAR_CAMPO"] = new()
        {
            TipoValidacion = "COMPARAR_CAMPO",
            UsaParametro1 = true,
            UsaParametro2 = true,
            EtiquetaP1 = "Operador",
            EtiquetaP2 = "Valor a comparar",
            PlaceholderP1 = "Selecciona operador",
            PlaceholderP2 = "Ej: 12  o  APPROVED|REJECTED  para EN_LISTA",
            OpcionesP1 = new[]
            {
                new OpcionParametro("IGUAL",       "= (igual)"),
                new OpcionParametro("DISTINTO",    "!= (distinto)"),
                new OpcionParametro("MAYOR",       "> (mayor)"),
                new OpcionParametro("MENOR",       "< (menor)"),
                new OpcionParametro("MAYOR_IGUAL", ">= (mayor o igual)"),
                new OpcionParametro("MENOR_IGUAL", "<= (menor o igual)"),
                new OpcionParametro("EN_LISTA",    "IN (en lista, separar con |)"),
                new OpcionParametro("EMPIEZA_CON", "STARTSWITH (empieza con)"),
                new OpcionParametro("CONTIENE",    "CONTAINS (contiene)")
            },
            Nivel = NivelSeguridadEdicion.Precaucion,
            Advertencia = "Compara el valor de CampoRuta contra Valor usando el operador elegido. La regla DISPARA cuando la condicion se cumple (describe el caso de error). Si CampoRuta apunta a un campo inexistente, la regla queda silenciosamente desactivada."
        }
    };

    // =========================================================
    // REGLAS POR CATEGORIA (tabla ReglasCategoria)
    // =========================================================

    private static readonly Dictionary<string, TipoReglaInfo> Categorias = new(StringComparer.OrdinalIgnoreCase)
    {
        ["FECHA_INICIO_IGUAL_FIN"] = new() { TipoValidacion = "FECHA_INICIO_IGUAL_FIN" },
        ["AMOUNT_DEBE_SER_CERO"] = new() { TipoValidacion = "AMOUNT_DEBE_SER_CERO" },
        ["HORA_INICIO_OBLIGATORIA"] = new() { TipoValidacion = "HORA_INICIO_OBLIGATORIA" },
        ["HORA_INICIO_NO_REQUERIDA"] = new() { TipoValidacion = "HORA_INICIO_NO_REQUERIDA" },
        ["FIN_SEMANA_REQUIERE_FESTIVO"] = new() { TipoValidacion = "FIN_SEMANA_REQUIERE_FESTIVO" },
        ["FESTIVO_EN_DIA_LABORAL"] = new() { TipoValidacion = "FESTIVO_EN_DIA_LABORAL" },

        ["AMOUNT_MAX_HORAS"] = new()
        {
            TipoValidacion = "AMOUNT_MAX_HORAS",
            UsaParametro1 = true,
            EtiquetaP1 = "Horas maximas",
            PlaceholderP1 = "Ej: 12"
        },

        // Se guarda como numero (0..6) que mapea a System.DayOfWeek en .NET.
        // El validador usa Enum.TryParse, asi que tambien acepta nombres en
        // ingles (Monday, Tuesday...). Usamos numeros para consistencia con
        // los datos ya existentes en la BD y mostramos etiqueta bilingue en
        // la UI para que sea inequivoca.
        ["FECHA_DIA_SEMANA"] = new()
        {
            TipoValidacion = "FECHA_DIA_SEMANA",
            UsaParametro1 = true,
            EtiquetaP1 = "Dia de la semana esperado",
            OpcionesP1 = new[]
            {
                new OpcionParametro("0", "Domingo (Sunday)"),
                new OpcionParametro("1", "Lunes (Monday)"),
                new OpcionParametro("2", "Martes (Tuesday)"),
                new OpcionParametro("3", "Miercoles (Wednesday)"),
                new OpcionParametro("4", "Jueves (Thursday)"),
                new OpcionParametro("5", "Viernes (Friday)"),
                new OpcionParametro("6", "Sabado (Saturday)")
            }
        },

        ["HORA_EN_RANGO"] = new()
        {
            TipoValidacion = "HORA_EN_RANGO",
            UsaParametro1 = true,
            UsaParametro2 = true,
            EtiquetaP1 = "Hora inicio (HH:mm:ss)",
            EtiquetaP2 = "Hora fin (HH:mm:ss)",
            PlaceholderP1 = "06:00:00",
            PlaceholderP2 = "18:00:00",
            Nivel = NivelSeguridadEdicion.Precaucion,
            Advertencia = "Formato estricto HH:mm:ss. Una hora mal escrita desactiva la regla sin aviso."
        },

        ["HORA_EN_RANGO_NOCTURNO"] = new()
        {
            TipoValidacion = "HORA_EN_RANGO_NOCTURNO",
            UsaParametro1 = true,
            UsaParametro2 = true,
            EtiquetaP1 = "Inicio de noche (HH:mm:ss)",
            EtiquetaP2 = "Fin de noche (HH:mm:ss)",
            PlaceholderP1 = "22:00:00",
            PlaceholderP2 = "06:00:00",
            Nivel = NivelSeguridadEdicion.Precaucion,
            Advertencia = "Formato estricto HH:mm:ss. El fin suele ser menor que el inicio (cruza medianoche)."
        }
    };

    // =========================================================
    // REGLAS DE COMENTARIOS (tabla ReglasComentario)
    // =========================================================

    private static readonly Dictionary<string, TipoReglaInfo> Comentarios = new(StringComparer.OrdinalIgnoreCase)
    {
        ["COMMENT_OBLIGATORIO"] = new() { TipoValidacion = "COMMENT_OBLIGATORIO" },
        ["COMMENT_EMPRESA_VALIDA"] = new() { TipoValidacion = "COMMENT_EMPRESA_VALIDA" },
        ["COMMENT_DESCRIPCION_REQUERIDA"] = new() { TipoValidacion = "COMMENT_DESCRIPCION_REQUERIDA" },

        ["COMMENT_PREFIJO_CODIGO"] = new()
        {
            TipoValidacion = "COMMENT_PREFIJO_CODIGO",
            UsaParametro1 = true,
            EtiquetaP1 = "Prefijos validos (separados por | )",
            PlaceholderP1 = "ES1-|PT1",
            Nivel = NivelSeguridadEdicion.Precaucion,
            Advertencia = "Los prefijos se comparan al inicio de cada token. Espacios o caracteres extra los invalidan."
        }
    };

    // =========================================================
    // CODIGOS BLOQUEADOS (inmutables aunque su tipo sea editable)
    //
    // Anadir aqui los codigos especificos (tabla ReglasValidacion.Codigo o
    // ReglasCategoria.Codigo) que NO deben modificarse desde la UI. El resto
    // de reglas del mismo tipo siguen editables con normalidad.
    //
    // Ejemplos tipicos que podrian bloquearse:
    //   "CAT-001", // AMOUNT_DEBE_SER_CERO para ON_CALL (invariante de negocio)
    //   "CAT-041", // FIN_SEMANA_REQUIERE_FESTIVO (politica fija)
    //   "FMT-023", // Decimal positivo para AmountInHours con el fix activo
    // =========================================================

    private static readonly HashSet<string> CodigosBloqueados = new(StringComparer.OrdinalIgnoreCase)
    {
        // Dejar vacio hasta que negocio decida que reglas son intocables.
        "CAT-040"
    };

    // =========================================================
    // Lookup
    // =========================================================

    public static TipoReglaInfo InfoGeneral(string tipo) =>
        Generales.TryGetValue(tipo ?? string.Empty, out var info) ? info : Vacio;

    public static TipoReglaInfo InfoCategoria(string tipo) =>
        Categorias.TryGetValue(tipo ?? string.Empty, out var info) ? info : Vacio;

    public static TipoReglaInfo InfoComentario(string tipo) =>
        Comentarios.TryGetValue(tipo ?? string.Empty, out var info) ? info : Vacio;

    /// <summary>Nombres de todos los tipos conocidos para reglas generales.</summary>
    public static IEnumerable<string> TiposGenerales => Generales.Keys.OrderBy(k => k);

    /// <summary>Nombres de todos los tipos conocidos para reglas de categoria.</summary>
    public static IEnumerable<string> TiposCategoria => Categorias.Keys.OrderBy(k => k);

    /// <summary>Nombres de todos los tipos conocidos para reglas de comentarios.</summary>
    public static IEnumerable<string> TiposComentario => Comentarios.Keys.OrderBy(k => k);

    // =========================================================
    // VALIDACION DE TIPO (anti-zombie)
    // Antes de insertar una regla nueva en BD, verificar que el TipoValidacion
    // este registrado aqui. Sino la regla nunca disparara errores en runtime
    // (el switch del Validador la ignora) -> "regla zombie".
    // =========================================================

    public static bool EsTipoGeneralValido(string? tipo) =>
        !string.IsNullOrWhiteSpace(tipo) && Generales.ContainsKey(tipo);

    public static bool EsTipoCategoriaValido(string? tipo) =>
        !string.IsNullOrWhiteSpace(tipo) && Categorias.ContainsKey(tipo);

    public static bool EsTipoComentarioValido(string? tipo) =>
        !string.IsNullOrWhiteSpace(tipo) && Comentarios.ContainsKey(tipo);

    /// <summary>
    /// Devuelve true si la regla esta bloqueada para edicion por cualquiera
    /// de las dos vias: su tipo esta marcado SoloLectura, o su codigo esta
    /// en la lista CodigosBloqueados.
    /// </summary>
    public static bool EsBloqueada(string? codigo, TipoReglaInfo info)
    {
        if (info.SoloLectura) return true;
        if (!string.IsNullOrWhiteSpace(codigo) && CodigosBloqueados.Contains(codigo)) return true;
        return false;
    }

    /// <summary>
    /// Normaliza un par de parametros a lo que la BD deberia guardar:
    /// si el tipo no usa un parametro dado, devuelve null para ese slot
    /// aunque el cliente haya mandado valor (defensa server-side).
    /// </summary>
    public static (string? P1, string? P2) NormalizarParametros(
        TipoReglaInfo info, string? p1, string? p2)
    {
        return (
            info.UsaParametro1 ? p1 : null,
            info.UsaParametro2 ? p2 : null
        );
    }

    /// <summary>
    /// Dado un conjunto de opciones y un valor crudo, devuelve la etiqueta
    /// legible. Si el valor no corresponde a ninguna opcion conocida, se
    /// devuelve el valor crudo (para no ocultar datos heredados).
    /// </summary>
    public static string? EtiquetaParaValor(IReadOnlyList<OpcionParametro>? opciones, string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return valor;
        if (opciones == null) return valor;
        var opcion = opciones.FirstOrDefault(o =>
            string.Equals(o.Valor, valor, StringComparison.OrdinalIgnoreCase));
        return opcion != null ? opcion.Etiqueta : valor;
    }

    /// <summary>
    /// Formatea los dos parametros de una regla para mostrar en la tabla.
    /// Sustituye valores crudos por etiquetas cuando hay opciones definidas,
    /// omite parametros no usados, y devuelve "-" si no hay nada que mostrar.
    /// </summary>
    public static string FormatearParametros(TipoReglaInfo info, string? p1, string? p2)
    {
        var labelP1 = info.UsaParametro1 ? EtiquetaParaValor(info.OpcionesP1, p1) : null;
        var labelP2 = info.UsaParametro2 ? EtiquetaParaValor(info.OpcionesP2, p2) : null;
        var partes = new[] { labelP1, labelP2 }
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToArray();
        return partes.Length == 0 ? "-" : string.Join(" | ", partes);
    }
}

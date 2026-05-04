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
/// Opcion predefinida para un parametro. Cuando un tipo de regla tiene
/// opciones cerradas (ej. dias de la semana), la UI renderiza un
/// <c>&lt;select&gt;</c> con estas opciones en lugar de un input libre.
/// </summary>
/// <param name="Valor">Lo que se guarda en BD (ej. "1").</param>
/// <param name="Etiqueta">Lo que ve el usuario (ej. "Lunes (Monday)").</param>
public record OpcionParametro(string Valor, string Etiqueta);

/// <summary>
/// Describe como interpretar los parametros de un tipo de regla concreto:
/// si los usa, que significan, que placeholder sugerir, y que tan riesgoso
/// es editarlos desde la UI. Tambien guarda metadatos para presentacion en
/// los modales de creacion (etiqueta humana, categoria, descripcion, ejemplo).
/// </summary>
public class TipoReglaInfo
{
    public string TipoValidacion { get; init; } = string.Empty;

    /// <summary>
    /// Nombre legible para humanos. Se muestra en el dropdown de seleccion
    /// en lugar del identificador tecnico (ej. "Texto obligatorio" en vez
    /// de "OBLIGATORIO_TEXTO"). Si esta vacio se muestra el identificador.
    /// </summary>
    public string EtiquetaHumana { get; init; } = string.Empty;

    /// <summary>
    /// Categoria amplia para agrupar el tipo en el dropdown via
    /// &lt;optgroup&gt;. Ejemplos: "Obligatoriedad", "Formato numerico",
    /// "Fechas", "Comparaciones".
    /// </summary>
    public string Categoria { get; init; } = "Otros";

    /// <summary>
    /// Frase corta que explica cuando dispara la regla. Se muestra debajo
    /// del select en los modales de creacion para guiar al manager.
    /// </summary>
    public string DescripcionAyuda { get; init; } = string.Empty;

    /// <summary>
    /// Ejemplo de uso real, mostrado junto a la descripcion. Util para que
    /// el manager visualice como configurar la regla.
    /// </summary>
    public string Ejemplo { get; init; } = string.Empty;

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

    /// <summary>
    /// Etiqueta que se muestra en la UI: prefiere EtiquetaHumana, cae al
    /// identificador tecnico si la primera no se ha definido.
    /// </summary>
    public string EtiquetaParaUI =>
        string.IsNullOrWhiteSpace(EtiquetaHumana) ? TipoValidacion : EtiquetaHumana;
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
    // CATEGORIAS para agrupar en el dropdown de creacion
    // =========================================================
    private const string GrupoObligatoriedad = "Obligatoriedad";
    private const string GrupoFormatoTexto = "Formato de texto";
    private const string GrupoFormatoNumerico = "Formato numerico";
    private const string GrupoFechas = "Fechas";
    private const string GrupoComparacion = "Comparaciones";
    private const string GrupoSubtipo = "Subtipo";
    private const string GrupoCategoriaFecha = "Fechas y dias";
    private const string GrupoCategoriaHora = "Horas";
    private const string GrupoCategoriaImporte = "Importes";
    private const string GrupoComentarioContenido = "Contenido del comentario";
    private const string GrupoComentarioFormato = "Formato del comentario";

    // =========================================================
    // REGLAS GENERALES (tabla ReglasValidacion)
    // =========================================================

    private static readonly Dictionary<string, TipoReglaInfo> Generales = new(StringComparer.OrdinalIgnoreCase)
    {
        ["OBLIGATORIO_ENTERO"] = new()
        {
            TipoValidacion = "OBLIGATORIO_ENTERO",
            EtiquetaHumana = "Numero entero obligatorio",
            Categoria = GrupoObligatoriedad,
            DescripcionAyuda = "Dispara si el numero entero es 0 o nulo.",
            Ejemplo = "Ej: ManagerID no puede ser 0."
        },
        ["OBLIGATORIO_TEXTO"] = new()
        {
            TipoValidacion = "OBLIGATORIO_TEXTO",
            EtiquetaHumana = "Texto obligatorio",
            Categoria = GrupoObligatoriedad,
            DescripcionAyuda = "Dispara si el texto esta vacio o es nulo.",
            Ejemplo = "Ej: NombreEmpleado obligatorio."
        },
        ["OBLIGATORIO_FECHA"] = new()
        {
            TipoValidacion = "OBLIGATORIO_FECHA",
            EtiquetaHumana = "Fecha obligatoria",
            Categoria = GrupoObligatoriedad,
            DescripcionAyuda = "Dispara si la fecha es nula o el valor minimo.",
            Ejemplo = "Ej: DateCreated debe estar."
        },
        ["FORMATO_EMAIL"] = new()
        {
            TipoValidacion = "FORMATO_EMAIL",
            EtiquetaHumana = "Email valido",
            Categoria = GrupoFormatoTexto,
            DescripcionAyuda = "Dispara si el texto no parece un email valido.",
            Ejemplo = "Ej: empleado@dxc.com."
        },
        ["FORMATO_ENTERO_POSITIVO"] = new()
        {
            TipoValidacion = "FORMATO_ENTERO_POSITIVO",
            EtiquetaHumana = "Entero positivo (>0)",
            Categoria = GrupoFormatoNumerico,
            DescripcionAyuda = "Dispara si el entero es <= 0.",
            Ejemplo = "Ej: IdSolicitud > 0."
        },
        ["FORMATO_DECIMAL_NEGATIVO"] = new()
        {
            TipoValidacion = "FORMATO_DECIMAL_NEGATIVO",
            EtiquetaHumana = "Decimal no negativo",
            Categoria = GrupoFormatoNumerico,
            DescripcionAyuda = "Dispara si el decimal es negativo.",
            Ejemplo = "Ej: HorasPagadas no puede ser negativo."
        },
        ["FORMATO_DECIMAL_POSITIVO"] = new()
        {
            TipoValidacion = "FORMATO_DECIMAL_POSITIVO",
            EtiquetaHumana = "Decimal positivo (>0)",
            Categoria = GrupoFormatoNumerico,
            DescripcionAyuda = "Dispara si el decimal es <= 0.",
            Ejemplo = "Ej: AmountInHours debe ser > 0."
        },
        ["FORMATO_SOLO_DIGITOS"] = new()
        {
            TipoValidacion = "FORMATO_SOLO_DIGITOS",
            EtiquetaHumana = "Solo digitos numericos",
            Categoria = GrupoFormatoTexto,
            DescripcionAyuda = "Dispara si el texto contiene caracteres no numericos.",
            Ejemplo = "Ej: ID empleado solo digitos."
        },
        ["FORMATO_CONTIENE_ESPACIO"] = new()
        {
            TipoValidacion = "FORMATO_CONTIENE_ESPACIO",
            EtiquetaHumana = "Debe contener espacio",
            Categoria = GrupoFormatoTexto,
            DescripcionAyuda = "Dispara si el texto NO contiene un espacio.",
            Ejemplo = "Ej: Nombre completo (al menos 2 palabras)."
        },
        ["FORMATO_FECHA_FUTURA"] = new()
        {
            TipoValidacion = "FORMATO_FECHA_FUTURA",
            EtiquetaHumana = "Fecha NO en futuro",
            Categoria = GrupoFechas,
            DescripcionAyuda = "Dispara si la fecha esta en el futuro.",
            Ejemplo = "Ej: FechaInicio no puede ser despues de hoy."
        },
        ["SUBTIPO_VALIDO"] = new()
        {
            TipoValidacion = "SUBTIPO_VALIDO",
            EtiquetaHumana = "Subtipo registrado",
            Categoria = GrupoSubtipo,
            DescripcionAyuda = "Dispara si el subtipo no esta en la lista de SubtiposValidos.",
            Ejemplo = "Ej: el codigo del subtipo debe estar en BD."
        },

        ["FORMATO_RANGO_MAX"] = new()
        {
            TipoValidacion = "FORMATO_RANGO_MAX",
            EtiquetaHumana = "Valor maximo",
            Categoria = GrupoFormatoNumerico,
            DescripcionAyuda = "Dispara si el valor supera el maximo configurado.",
            Ejemplo = "Ej: AmountInHours maximo 24.",
            UsaParametro1 = true,
            EtiquetaP1 = "Valor maximo",
            PlaceholderP1 = "Ej: 24"
        },

        ["FORMATO_LONGITUD_MAX"] = new()
        {
            TipoValidacion = "FORMATO_LONGITUD_MAX",
            EtiquetaHumana = "Longitud maxima de texto",
            Categoria = GrupoFormatoTexto,
            DescripcionAyuda = "Dispara si el texto supera la longitud maxima.",
            Ejemplo = "Ej: Descripcion maximo 250 caracteres.",
            UsaParametro1 = true,
            EtiquetaP1 = "Longitud maxima (caracteres)",
            PlaceholderP1 = "Ej: 250"
        },

        ["FORMATO_FECHA_FUTURA_DIAS"] = new()
        {
            TipoValidacion = "FORMATO_FECHA_FUTURA_DIAS",
            EtiquetaHumana = "Fecha futura limitada a N dias",
            Categoria = GrupoFechas,
            DescripcionAyuda = "Dispara si la fecha esta a mas de N dias en el futuro.",
            Ejemplo = "Ej: solicitud no mas de 30 dias en el futuro.",
            UsaParametro1 = true,
            EtiquetaP1 = "Dias maximos en el futuro",
            PlaceholderP1 = "Ej: 30"
        },

        ["FORMATO_FECHA_MINIMA"] = new()
        {
            TipoValidacion = "FORMATO_FECHA_MINIMA",
            EtiquetaHumana = "Fecha minima permitida",
            Categoria = GrupoFechas,
            DescripcionAyuda = "Dispara si la fecha es anterior a la fecha indicada.",
            Ejemplo = "Ej: no se aceptan fechas antes de 2024-01-01.",
            UsaParametro1 = true,
            EtiquetaP1 = "Fecha minima",
            PlaceholderP1 = "YYYY-MM-DD",
            Nivel = NivelSeguridadEdicion.Precaucion,
            Advertencia = "Usa formato ISO (YYYY-MM-DD). Un formato invalido deja pasar todas las fechas sin validar."
        },

        ["FORMATO_MULTIPLO"] = new()
        {
            TipoValidacion = "FORMATO_MULTIPLO",
            EtiquetaHumana = "Multiplo de un numero",
            Categoria = GrupoFormatoNumerico,
            DescripcionAyuda = "Dispara si el numero no es multiplo del valor indicado.",
            Ejemplo = "Ej: horas en multiplos de 0.5.",
            UsaParametro1 = true,
            EtiquetaP1 = "Multiplo",
            PlaceholderP1 = "Ej: 0.5"
        },

        ["FORMATO_ESTADO_VALIDO"] = new()
        {
            TipoValidacion = "FORMATO_ESTADO_VALIDO",
            EtiquetaHumana = "Estado dentro de lista permitida",
            Categoria = GrupoComparacion,
            DescripcionAyuda = "Dispara si el valor no esta en la lista permitida.",
            Ejemplo = "Ej: estado debe ser APPROVED, REJECTED o PENDING.",
            UsaParametro1 = true,
            EtiquetaP1 = "Valores validos (separados por | )",
            PlaceholderP1 = "APPROVED|REJECTED|PENDING"
        },

        ["FORMATO_VALOR_IGUAL"] = new()
        {
            TipoValidacion = "FORMATO_VALOR_IGUAL",
            EtiquetaHumana = "Valor igual a un texto",
            Categoria = GrupoComparacion,
            DescripcionAyuda = "Dispara si el valor es IGUAL al texto indicado (lo contrario de lo que parece).",
            Ejemplo = "Ej: estado distinto de SUBMITTED (dispara cuando es SUBMITTED).",
            UsaParametro1 = true,
            EtiquetaP1 = "Valor a comparar",
            PlaceholderP1 = "Ej: SUBMITTED"
        },

        ["FORMATO_FECHA_ANTERIOR_A_CAMPO"] = new()
        {
            TipoValidacion = "FORMATO_FECHA_ANTERIOR_A_CAMPO",
            EtiquetaHumana = "Fecha anterior a otro campo del modelo",
            Categoria = GrupoFechas,
            DescripcionAyuda = "Dispara si la fecha del campo es anterior a la del campo de referencia.",
            Ejemplo = "Ej: FechaInicio antes de FechaFin.",
            UsaParametro1 = true,
            EtiquetaP1 = "Campo de referencia (CampoRuta exacto)",
            PlaceholderP1 = "detalles.FechaFin",
            Nivel = NivelSeguridadEdicion.Peligroso,
            Advertencia = "Este parametro es un nombre interno del modelo de Solicitud. Si lo cambias a un campo que no existe, la regla quedara deshabilitada en silencio."
        },

        ["FORMATO_REGEX"] = new()
        {
            TipoValidacion = "FORMATO_REGEX",
            EtiquetaHumana = "Patron regex",
            Categoria = GrupoFormatoTexto,
            DescripcionAyuda = "Dispara si el texto NO encaja con la expresion regular.",
            Ejemplo = "Ej: codigo tipo ABC-123 con patron ^[A-Z]{3}-\\d+$.",
            UsaParametro1 = true,
            EtiquetaP1 = "Patron (regex)",
            PlaceholderP1 = "^[A-Z]{3}-\\d+$",
            Nivel = NivelSeguridadEdicion.Peligroso,
            Advertencia = "Una regex mal formada puede dejar pasar datos invalidos o bloquear entradas validas. Prueba el patron en regex101 antes de guardar."
        },

        ["COMPARAR_CAMPO"] = new()
        {
            TipoValidacion = "COMPARAR_CAMPO",
            EtiquetaHumana = "Comparacion generica (>, <, =, IN, etc.)",
            Categoria = GrupoComparacion,
            DescripcionAyuda = "Compara CampoRuta contra un valor con el operador elegido. Dispara cuando la condicion se cumple.",
            Ejemplo = "Ej: AmountInHours > 12.",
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
        },
        ["FORMATO_NUMERO_MENOR_QUE"] = new()
        {
            TipoValidacion = "FORMATO_NUMERO_MENOR_QUE",
            EtiquetaHumana = "Número menor que (<)",
            Categoria = GrupoFormatoNumerico,
            DescripcionAyuda = "Dispara si el número NO es estrictamente menor que el límite.",
            Ejemplo = "Ej: Horas < 12",
            UsaParametro1 = true,
            EtiquetaP1 = "Límite numérico",
            PlaceholderP1 = "Ej: 12"
        },
        ["FORMATO_NUMERO_MAYOR_QUE"] = new()
        {
            TipoValidacion = "FORMATO_NUMERO_MAYOR_QUE",
            EtiquetaHumana = "Número mayor que (>)",
            Categoria = GrupoFormatoNumerico,
            DescripcionAyuda = "Dispara si el número NO es estrictamente mayor que el límite.",
            Ejemplo = "Ej: Horas > 0",
            UsaParametro1 = true,
            EtiquetaP1 = "Límite numérico",
            PlaceholderP1 = "Ej: 0"
        },
        ["FORMATO_CAMPO_CONTIENE"] = new()
        {
            TipoValidacion = "FORMATO_CAMPO_CONTIENE",
            EtiquetaHumana = "El campo contiene texto",
            Categoria = GrupoFormatoTexto,
            DescripcionAyuda = "Dispara si el campo no contiene la palabra indicada.",
            Ejemplo = "Ej: Debe contener 'Urgente'",
            UsaParametro1 = true,
            EtiquetaP1 = "Texto a buscar",
            PlaceholderP1 = "Ej: Urgente"
        },
        ["FORMATO_LONGITUD_MINIMA"] = new()
        {
            TipoValidacion = "FORMATO_LONGITUD_MINIMA",
            EtiquetaHumana = "Longitud mínima",
            Categoria = GrupoFormatoTexto,
            DescripcionAyuda = "Dispara si el texto tiene menos caracteres de los indicados.",
            Ejemplo = "Ej: Mínimo 10 caracteres",
            UsaParametro1 = true,
            EtiquetaP1 = "Caracteres mínimos",
            PlaceholderP1 = "Ej: 10"
        },
        ["FORMATO_FECHA_MENOR_QUE"] = new()
        {
            TipoValidacion = "FORMATO_FECHA_MENOR_QUE",
            EtiquetaHumana = "Fecha menor que (<)",
            Categoria = GrupoFechas,
            DescripcionAyuda = "Dispara si la fecha es igual o posterior a la indicada.",
            Ejemplo = "Ej: Antes de 2024-12-31",
            UsaParametro1 = true,
            EtiquetaP1 = "Fecha límite (YYYY-MM-DD)",
            PlaceholderP1 = "Ej: 2024-12-31"
        },
        ["FORMATO_FECHA_MAYOR_QUE"] = new()
        {
            TipoValidacion = "FORMATO_FECHA_MAYOR_QUE",
            EtiquetaHumana = "Fecha mayor que (>)",
            Categoria = GrupoFechas,
            DescripcionAyuda = "Dispara si la fecha es igual o anterior a la indicada.",
            Ejemplo = "Ej: Después de 2024-01-01",
            UsaParametro1 = true,
            EtiquetaP1 = "Fecha límite (YYYY-MM-DD)",
            PlaceholderP1 = "Ej: 2024-01-01"
        },
        ["FORMATO_FECHA_MAXIMA"] = new()
        {
            TipoValidacion = "FORMATO_FECHA_MAXIMA",
            EtiquetaHumana = "Fecha máxima permitida",
            Categoria = GrupoFechas,
            DescripcionAyuda = "Dispara si la fecha es posterior a la indicada.",
            Ejemplo = "Ej: Hasta 2025-01-01",
            UsaParametro1 = true,
            EtiquetaP1 = "Fecha máxima (YYYY-MM-DD)",
            PlaceholderP1 = "Ej: 2025-01-01"
        }

    };

    // =========================================================
    // REGLAS POR CATEGORIA (tabla ReglasCategoria)
    // =========================================================

    private static readonly Dictionary<string, TipoReglaInfo> Categorias = new(StringComparer.OrdinalIgnoreCase)
    {
        ["FECHA_INICIO_IGUAL_FIN"] = new()
        {
            TipoValidacion = "FECHA_INICIO_IGUAL_FIN",
            EtiquetaHumana = "Fecha inicio igual a fecha fin (1 dia)",
            Categoria = GrupoCategoriaFecha,
            DescripcionAyuda = "Dispara si las fechas no coinciden (la solicitud cubre mas de un dia).",
            Ejemplo = "Ej: ON_CALL siempre cubre un solo dia."
        },
        ["AMOUNT_DEBE_SER_CERO"] = new()
        {
            TipoValidacion = "AMOUNT_DEBE_SER_CERO",
            EtiquetaHumana = "Importe debe ser 0",
            Categoria = GrupoCategoriaImporte,
            DescripcionAyuda = "Dispara si el importe no es 0.",
            Ejemplo = "Ej: ON_CALL: amount = 0 horas (no se computa)."
        },
        ["HORA_INICIO_OBLIGATORIA"] = new()
        {
            TipoValidacion = "HORA_INICIO_OBLIGATORIA",
            EtiquetaHumana = "Hora inicio obligatoria",
            Categoria = GrupoCategoriaHora,
            DescripcionAyuda = "Dispara si la hora de inicio esta vacia.",
            Ejemplo = "Ej: INTERVENCION requiere hora especifica."
        },
        ["HORA_INICIO_NO_REQUERIDA"] = new()
        {
            TipoValidacion = "HORA_INICIO_NO_REQUERIDA",
            EtiquetaHumana = "Hora inicio NO requerida",
            Categoria = GrupoCategoriaHora,
            DescripcionAyuda = "Dispara si se especifica hora cuando no debe haberla.",
            Ejemplo = "Ej: AUSENCIA: solicitud de dia completo, sin hora."
        },
        ["FIN_SEMANA_REQUIERE_FESTIVO"] = new()
        {
            TipoValidacion = "FIN_SEMANA_REQUIERE_FESTIVO",
            EtiquetaHumana = "Fin de semana requiere subtipo festivo",
            Categoria = GrupoCategoriaFecha,
            DescripcionAyuda = "Dispara si la fecha cae en sabado o domingo y el subtipo no esta marcado como festivo.",
            Ejemplo = "Ej: trabajo en sabado debe usar subtipo HOLIDAY."
        },
        ["FESTIVO_EN_DIA_LABORAL"] = new()
        {
            TipoValidacion = "FESTIVO_EN_DIA_LABORAL",
            EtiquetaHumana = "Subtipo festivo cae en dia laboral",
            Categoria = GrupoCategoriaFecha,
            DescripcionAyuda = "Dispara si la fecha cae lunes-viernes y el subtipo es festivo.",
            Ejemplo = "Ej: HOLIDAY usado en miercoles (incoherente)."
        },

        ["AMOUNT_MAX_HORAS"] = new()
        {
            TipoValidacion = "AMOUNT_MAX_HORAS",
            EtiquetaHumana = "Importe maximo de horas",
            Categoria = GrupoCategoriaImporte,
            DescripcionAyuda = "Dispara si el importe supera las horas maximas configuradas.",
            Ejemplo = "Ej: una intervencion no debe superar 12 horas.",
            UsaParametro1 = true,
            EtiquetaP1 = "Horas maximas",
            PlaceholderP1 = "Ej: 12"
        },

        ["FECHA_DIA_SEMANA"] = new()
        {
            TipoValidacion = "FECHA_DIA_SEMANA",
            EtiquetaHumana = "Solo en un dia de la semana",
            Categoria = GrupoCategoriaFecha,
            DescripcionAyuda = "Dispara si la fecha NO cae en el dia indicado.",
            Ejemplo = "Ej: GUARDIA semanal solo se acepta en lunes.",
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
            EtiquetaHumana = "Hora dentro de rango (diurno)",
            Categoria = GrupoCategoriaHora,
            DescripcionAyuda = "Dispara si la hora de inicio esta fuera del rango horario indicado.",
            Ejemplo = "Ej: SERV TIME diurno entre 06:00 y 18:00.",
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
            EtiquetaHumana = "Hora dentro de rango nocturno (cruza medianoche)",
            Categoria = GrupoCategoriaHora,
            DescripcionAyuda = "Dispara si la hora de inicio esta fuera del rango nocturno (cruza la medianoche).",
            Ejemplo = "Ej: NIGHT entre 22:00 y 06:00.",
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
        ["COMMENT_OBLIGATORIO"] = new()
        {
            TipoValidacion = "COMMENT_OBLIGATORIO",
            EtiquetaHumana = "Comentario obligatorio",
            Categoria = GrupoComentarioContenido,
            DescripcionAyuda = "Dispara si el campo Comments/Notes esta vacio.",
            Ejemplo = "Ej: la solicitud requiere texto en Comments/Notes."
        },
        ["COMMENT_EMPRESA_VALIDA"] = new()
        {
            TipoValidacion = "COMMENT_EMPRESA_VALIDA",
            EtiquetaHumana = "Empresa reconocida en el texto",
            Categoria = GrupoComentarioContenido,
            DescripcionAyuda = "Dispara si el comentario no menciona ninguna empresa de EmpresasValidas.",
            Ejemplo = "Ej: el comentario debe nombrar BBVA, Mapfre, etc."
        },
        ["COMMENT_DESCRIPCION_REQUERIDA"] = new()
        {
            TipoValidacion = "COMMENT_DESCRIPCION_REQUERIDA",
            EtiquetaHumana = "Descripcion (no solo codigo y empresa)",
            Categoria = GrupoComentarioContenido,
            DescripcionAyuda = "Dispara si tras quitar el codigo y la empresa no queda nada descriptivo.",
            Ejemplo = "Ej: Solo 'ES1-1AB BBVA' no basta; falta motivo del trabajo.",
            UsaParametro1 = true
        },

        ["COMMENT_PREFIJO_CODIGO"] = new()
        {
            TipoValidacion = "COMMENT_PREFIJO_CODIGO",
            EtiquetaHumana = "Codigo con prefijo permitido",
            Categoria = GrupoComentarioFormato,
            DescripcionAyuda = "Dispara si el comentario no contiene un token con uno de los prefijos validos.",
            Ejemplo = "Ej: el comentario debe llevar ES1- o PT1.",
            UsaParametro1 = true,
            EtiquetaP1 = "Prefijos validos (separados por | )",
            PlaceholderP1 = "ES1-|PT1",
            Nivel = NivelSeguridadEdicion.Precaucion,
            Advertencia = "Los prefijos se comparan al inicio de cada token. Espacios o caracteres extra los invalidan."
        },
        ["COMMENT_CONTIENE"] = new()
        {
            TipoValidacion = "COMMENT_CONTIENE",
            EtiquetaHumana = "Debe Contener",
            Categoria = GrupoComentarioContenido,
            DescripcionAyuda = "El comentario tiene que incluir obligatoriamente una palabra o frase exacta.",
            Ejemplo = "Ej: Urgente",
            UsaParametro1 = true, 
            EtiquetaP1 = "Palabra o frase",
            PlaceholderP1 = "Ej: Urgente"
        },
        ["COMMENT_NO_CONTIENE"] = new()
        {
            TipoValidacion = "COMMENT_NO_CONTIENE",
            EtiquetaHumana = "No Debe Contener",
            Categoria = GrupoComentarioContenido,
            DescripcionAyuda = "Falla si el empleado escribe una palabra o frase específica que no está permitida.",
            Ejemplo = "Ej: Insulto",
            UsaParametro1 = true, 
            EtiquetaP1 = "Palabra prohibida",
            PlaceholderP1 = "Ej: palabra"
        }
    };

    // =========================================================
    // CODIGOS BLOQUEADOS (inmutables aunque su tipo sea editable)
    // =========================================================

    private static readonly HashSet<string> CodigosBloqueados = new(StringComparer.OrdinalIgnoreCase)
    {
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

    /// <summary>
    /// Tipos generales agrupados por categoria, listos para renderizar en
    /// un dropdown con &lt;optgroup&gt;. Cada grupo viene ordenado por etiqueta.
    /// </summary>
    public static IEnumerable<IGrouping<string, TipoReglaInfo>> TiposGeneralesAgrupados =>
        Generales.Values
            .OrderBy(i => i.Categoria)
            .ThenBy(i => i.EtiquetaParaUI)
            .GroupBy(i => i.Categoria);

    public static IEnumerable<IGrouping<string, TipoReglaInfo>> TiposCategoriaAgrupados =>
        Categorias.Values
            .OrderBy(i => i.Categoria)
            .ThenBy(i => i.EtiquetaParaUI)
            .GroupBy(i => i.Categoria);

    public static IEnumerable<IGrouping<string, TipoReglaInfo>> TiposComentarioAgrupados =>
        Comentarios.Values
            .OrderBy(i => i.Categoria)
            .ThenBy(i => i.EtiquetaParaUI)
            .GroupBy(i => i.Categoria);

    // =========================================================
    // VALIDACION DE TIPO (anti-zombie)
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

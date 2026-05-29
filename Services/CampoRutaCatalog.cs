namespace ProyectoExcel.Services;

/// <summary>
/// Una entrada del catalogo de CampoRuta: el path interno usado por el
/// validador, una etiqueta humana y un tipo de dato aproximado para guiar
/// al manager al elegir.
/// </summary>
/// <param name="Ruta">Path tal cual lo espera Validador_solicitud.ObtenerValor (ej. "detalles.AmountInHours").</param>
/// <param name="Etiqueta">Etiqueta legible (ej. "Importe en horas").</param>
/// <param name="Tipo">Tipo de dato aproximado (texto, numero, fecha, hora, booleano).</param>
public record CampoRutaInfo(string Ruta, string Etiqueta, string Tipo);

/// <summary>
/// Catalogo estatico de los CampoRuta que se ofrecen en el wizard / modal
/// de creacion de reglas. Solo incluye los campos que el manager VE en la
/// pantalla "Confirmar Validacion de Solicitud", agrupados igual que las
/// 5 secciones de ese modal:
///
///   1. Datos del Empleado    (4 campos)
///   2. Datos del Manager     (3 campos)
///   3. Detalles de Pago      (5 campos)
///   4. Informacion Solicitud (6 campos)
///   5. Comentarios / Notas   (1 campo)
///
/// Total: 19 campos.
///
/// Se usa para el autocompletado y filtrado del wizard: el manager elige
/// de aqui en lugar de teclear texto libre, y se evita la "regla zombie
/// por typo" en CampoRuta. El motor (<c>Validador_solicitud.ObtenerValor</c>)
/// soporta mas paths internos (SymbolicSourceType, OverrideShift, etc.)
/// que NO se exponen aqui porque no son visibles al manager. Si negocio
/// pidiera reglas sobre uno de esos campos en el futuro, basta con
/// anadir la entrada al final de la lista.
///
/// IMPORTANTE: si se anade un caso al switch de ObtenerValor, hay que
/// reflejarlo aqui SOLO si tiene sentido para el manager.
/// </summary>
public static class CampoRutaCatalog
{
    public static readonly IReadOnlyList<CampoRutaInfo> Disponibles = new List<CampoRutaInfo>
    {
        // =========================================================
        // SECCION 1 — Datos del Empleado
        // =========================================================
        new("IdEmpleado",                       "ID del empleado",                  "numero"),
        new("Empleado.NombreEmpleado",          "Nombre del empleado",              "texto"),
        new("Empleado.EmployeeEmail",           "Email del empleado",               "texto"),
        new("Empleado.CurrentEmployeePayrule",  "Payrule del empleado",             "texto"),

        // =========================================================
        // SECCION 2 — Datos del Manager
        // =========================================================
        new("ManagerID",                        "ID del manager",                   "numero"),
        new("Manager.ManagerName",              "Nombre del manager",               "texto"),
        new("Manager.ManagerEmail",             "Email del manager",                "texto"),

        // =========================================================
        // SECCION 3 — Detalles de Pago
        // =========================================================
        new("detalles.FechaInicio",             "Fecha de inicio",                  "fecha"),
        new("detalles.FechaFin",                "Fecha de fin",                     "fecha"),
        new("detalles.CodigoDePago",            "Codigo de pago",                   "numero"),
        new("detalles.AmountInHours",           "Horas (importe en horas)",         "numero"),
        new("detalles.HoraInicio",              "Hora de inicio",                   "hora"),

        // =========================================================
        // SECCION 4 — Informacion de la Solicitud
        // =========================================================
        new("IdSolicitud",                      "ID de la solicitud",               "numero"),
        new("RequestSubtype",                   "Subtipo (codigo)",                 "texto"),
        new("DateCreated",                      "Fecha de creacion",                "fecha"),
        new("DateFirstSubmitted",               "Fecha del primer envio",           "fecha"),
        new("CurrentRequestStatus",             "Estado actual",                    "texto"),
        new("CurrentRequestStatusDate",         "Fecha del estado actual",          "fecha"),

        // =========================================================
        // SECCION 5 — Comentarios / Notas
        // =========================================================
        new("detalles.CommentsNotes",           "Comments / Notes",                 "texto")
    };

    // =========================================================
    // CAMPOS DEL MODELO NO EXPUESTOS AL MANAGER
    // -------------------------------------------------------------------------
    // Los siguientes campos existen en Solicitud y el motor los puede leer
    // (Validador_solicitud.ObtenerValor), pero NO aparecen en el modal de
    // "Confirmar Validacion de Solicitud", asi que tampoco los ofrecemos en
    // el wizard de creacion de reglas. Si en algun momento negocio quisiera
    // crear una regla sobre uno de ellos, basta con descomentar la entrada
    // en la lista de arriba (ya esta soportada por el motor):
    //
    //   new("RequestType",                              "Tipo de solicitud",            "texto"),
    //   new("DaysSinceFirstSubmission",                 "Dias desde primer envio",      "numero"),
    //   new("CurrentRequestStatusDesc",                 "Descripcion del estado",       "texto"),
    //   new("Validada",                                 "Esta validada",                "booleano"),
    //   new("Empleado.CurrentEmployeeAccrualProfile",   "Accrual profile del empleado", "texto"),
    //   new("detalles.SymbolicSourceType",              "Symbolic source type",         "texto"),
    //   new("detalles.SymbolicAmountType",              "Symbolic amount type",         "texto"),
    //   new("detalles.UnavailableAmountHours",          "Horas no disponibles",         "numero"),
    //   new("detalles.OverrideShift",                   "Override shift",               "booleano"),
    //   new("detalles.CreateOpenShift",                 "Create open shift",            "booleano"),
    //   new("detalles.AutomaticApproval",               "Aprobacion automatica",        "booleano"),
    //
    // El modal clasico (Crear rapido) sigue permitiendo teclear el path
    // libremente, asi que un dev que quiera una regla puntual sobre uno
    // de estos campos puede hacerlo sin tocar el catalogo.
    // =========================================================
}

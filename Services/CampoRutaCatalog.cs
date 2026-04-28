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
/// Catalogo estatico de los CampoRuta validos que el motor sabe leer en
/// <c>Validador_solicitud.ObtenerValor</c>. Se usa para el autocompletado
/// del modal de creacion de reglas: el manager elige de aqui en lugar de
/// teclear texto libre, y se evita la "regla zombie por typo" en CampoRuta.
///
/// IMPORTANTE: si se anade un caso al switch de ObtenerValor, hay que
/// reflejarlo aqui. Lo contrario tambien: una entrada aqui sin contraparte
/// en ObtenerValor crearia una regla que el motor no sabe evaluar.
/// </summary>
public static class CampoRutaCatalog
{
    public static readonly IReadOnlyList<CampoRutaInfo> Disponibles = new List<CampoRutaInfo>
    {
        // ===== Solicitud (campos directos) =====
        new("IdSolicitud",                  "ID de solicitud",                  "numero"),
        new("IdEmpleado",                   "ID del empleado",                  "numero"),
        new("ManagerID",                    "ID del manager",                   "numero"),
        new("RequestType",                  "Tipo de solicitud",                "texto"),
        new("RequestSubtype",               "Subtipo (codigo)",                 "texto"),
        new("DateCreated",                  "Fecha de creacion",                "fecha"),
        new("DateFirstSubmitted",           "Fecha primer envio",               "fecha"),
        new("DaysSinceFirstSubmission",     "Dias desde primer envio",          "numero"),
        new("CurrentRequestStatus",         "Estado actual",                    "texto"),
        new("CurrentRequestStatusDate",     "Fecha del estado actual",          "fecha"),
        new("CurrentRequestStatusDesc",     "Descripcion del estado",           "texto"),
        new("Validada",                     "Esta validada",                    "booleano"),

        // ===== Empleado =====
        new("Empleado.NombreEmpleado",                  "Nombre del empleado",          "texto"),
        new("Empleado.EmployeeEmail",                   "Email del empleado",           "texto"),
        new("Empleado.CurrentEmployeePayrule",          "Payrule actual del empleado",  "texto"),
        new("Empleado.CurrentEmployeeAccrualProfile",   "Accrual profile del empleado", "texto"),

        // ===== Manager =====
        new("Manager.ManagerName",          "Nombre del manager",               "texto"),
        new("Manager.ManagerEmail",         "Email del manager",                "texto"),

        // ===== Detalle de la solicitud =====
        new("detalles.FechaInicio",                 "Fecha de inicio",              "fecha"),
        new("detalles.FechaFin",                    "Fecha de fin",                 "fecha"),
        new("detalles.HoraInicio",                  "Hora de inicio",               "hora"),
        new("detalles.CodigoDePago",                "Codigo de pago (ID)",          "numero"),
        new("detalles.AmountInHours",               "Importe en horas",             "numero"),
        new("detalles.SymbolicSourceType",          "Symbolic source type",         "texto"),
        new("detalles.SymbolicAmountType",          "Symbolic amount type",         "texto"),
        new("detalles.UnavailableAmountHours",      "Horas no disponibles",         "numero"),
        new("detalles.OverrideShift",               "Override shift",               "booleano"),
        new("detalles.CreateOpenShift",             "Create open shift",            "booleano"),
        new("detalles.AutomaticApproval",           "Aprobacion automatica",        "booleano"),
        new("detalles.CommentsNotes",               "Comments / Notes",             "texto")
    };
}

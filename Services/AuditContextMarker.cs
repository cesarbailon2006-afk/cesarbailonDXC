namespace ProyectoExcel.Services;

/// <summary>
/// Marcador de auditoria a nivel de conexion SQL Server.
///
/// Antes de cada mutacion sobre las tablas de reglas (ReglasValidacion,
/// ReglasCategoria, ReglasComentario), los DAOs prefijan su SQL con
/// <see cref="SetSql"/> para escribir el byte 0xCC en CONTEXT_INFO de la
/// sesion actual.
///
/// Los triggers <c>tr_Reglas*_Audit</c> leen ese byte: si lo ven, asumen que
/// la app ya escribio la fila de auditoria correspondiente y salen sin
/// duplicar. Si no lo ven (UPDATE desde script externo, deployment antiguo,
/// otra app), insertan una fila con
/// <c>ManagerName = '(externo o codigo antiguo)'</c>.
///
/// CONTEXT_INFO es por sesion. ADO.NET hace SP_RESET_CONNECTION al devolver
/// la conexion al pool, asi que NO persiste entre operaciones. Hay que
/// setearlo en CADA mutacion.
/// </summary>
public static class AuditContextMarker
{
    /// <summary>
    /// SQL prefix a incluir al inicio de cada mutacion sobre tablas de reglas.
    /// Setea CONTEXT_INFO de la sesion al byte sentinel 0xCC para que los
    /// triggers de auditoria sepan saltar la fila duplicada.
    /// </summary>
    public const string SetSql = "SET CONTEXT_INFO 0xCC; ";
}

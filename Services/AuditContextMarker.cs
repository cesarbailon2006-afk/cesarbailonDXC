namespace ProyectoExcel.Services;

/// <summary>
/// Marcador de auditoria a nivel de conexion MySQL.
///
/// Antes de cada mutacion sobre las tablas de reglas (ReglasValidacion,
/// ReglasCategoria, ReglasComentario), los DAOs prefijan su SQL con
/// <see cref="SetSql"/> para setear la variable de sesion @audit_marker = 1.
///
/// Los triggers de auditoria (si existen) leen esa variable: si la ven, asumen
/// que la app ya escribio la fila de auditoria correspondiente y salen sin
/// duplicar. Si no la ven (UPDATE desde script externo, deployment antiguo,
/// otra app), insertan una fila marcada como '(externo o codigo antiguo)'.
///
/// EQUIVALENCIAS RESPECTO A SQL SERVER:
///   - SQL Server usaba CONTEXT_INFO 0xCC (binary 1 byte sentinel).
///   - En MySQL usamos la variable de sesion @audit_marker = 1 (entero).
///   - Las variables de sesion @ en MySQL persisten durante toda la conexion
///     PERO el pool de conexiones de MySqlConnector las resetea al devolverla,
///     asi que hay que setearla en CADA mutacion igual que en SQL Server.
///   - Requiere Allow User Variables=True en la connection string (configurado
///     en appsettings.json).
/// </summary>
public static class AuditContextMarker
{
    /// <summary>
    /// SQL prefix a incluir al inicio de cada mutacion sobre tablas de reglas.
    /// Setea la variable de sesion @audit_marker para que los triggers de
    /// auditoria sepan saltar la fila duplicada.
    /// </summary>
    public const string SetSql = "SET @audit_marker = 1; ";
}

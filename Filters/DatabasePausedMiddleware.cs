using Microsoft.Data.SqlClient;

namespace ProyectoExcel.Filters;

/// <summary>
/// Captura excepciones de SQL Server cuando la base de datos serverless de
/// Azure esta despertando de un AutoPause (inactividad prolongada). En lugar
/// de mostrar un 500 generico, redirige a una pantalla de espera con auto-recarga.
///
/// Codigos de SqlException relevantes:
///   -2     Timeout al abrir conexion
///   40613  Database is not currently available (serverless resuming)
///   40197  The service has encountered an error (transient)
///   40501  The service is currently busy
///   49918, 49919, 49920  Resource limits transitorios
///
/// Si los retries automaticos de SqlClient (ConnectRetryCount/Interval) ya
/// terminaron sin exito, el usuario llega aqui y ve una pagina amigable
/// que recarga sola cada 8 segundos hasta que la BD esta lista.
/// </summary>
public class DatabasePausedMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<DatabasePausedMiddleware> _logger;

    private static readonly HashSet<int> CodigosBdNoDisponible = new()
    {
        -2,     // Timeout
        40613,  // Database not available (auto-paused)
        40197,  // Transient service error
        40501,  // Service busy
        49918, 49919, 49920  // Resource limits
    };

    public DatabasePausedMiddleware(RequestDelegate next, ILogger<DatabasePausedMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (SqlException ex) when (CodigosBdNoDisponible.Contains(ex.Number))
        {
            _logger.LogWarning(ex,
                "Azure SQL no disponible (codigo {Numero}). Redirigiendo a pagina de espera.",
                ex.Number);
            // No marcar response si ya se empezo a escribir
            if (!context.Response.HasStarted)
            {
                context.Response.Redirect($"/Home/DatabaseWakingUp?from={Uri.EscapeDataString(context.Request.Path + context.Request.QueryString)}");
            }
        }
        // Caso especial: el wrapper Microsoft.Data.SqlClient envuelve a veces
        // el SqlException dentro de una InvalidOperationException o AggregateException.
        catch (Exception ex) when (
            ex.InnerException is SqlException inner && CodigosBdNoDisponible.Contains(inner.Number))
        {
            _logger.LogWarning(ex,
                "Azure SQL no disponible (codigo interno {Numero}). Redirigiendo a pagina de espera.",
                ((SqlException)ex.InnerException!).Number);
            if (!context.Response.HasStarted)
            {
                context.Response.Redirect($"/Home/DatabaseWakingUp?from={Uri.EscapeDataString(context.Request.Path + context.Request.QueryString)}");
            }
        }
    }
}

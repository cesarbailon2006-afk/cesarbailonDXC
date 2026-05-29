using MySqlConnector;

namespace ProyectoExcel.Filters;

/// <summary>
/// Captura excepciones de conexion a MySQL cuando el servidor no esta
/// disponible (apagado, reiniciando, sin red). En lugar de mostrar un 500
/// generico, redirige a una pantalla de espera con auto-recarga.
///
/// En esta rama (Practicas_DXC_primer_año) la BD es MySQL local, asi que el
/// caso tipico no es el auto-pause de Azure SQL Serverless, sino:
///   - MySQL no arrancado todavia
///   - Reinicio del servicio
///   - Cambio de red / VPN
///
/// Codigos de MySqlException relevantes (MySQL error codes):
///   1042  Can't get hostname for your address (DNS / red)
///   1043  Bad handshake
///   1045  Access denied (creds incorrectas — NO se considera "no disponible")
///   1053  Server shutdown in progress
///   1129  Host is blocked because of many connection errors
///   2002  Can't connect (servidor caido)
///   2003  Can't connect to MySQL server (servidor caido / firewall)
///   2006  MySQL server has gone away
///   2013  Lost connection during query
///   2055  Connection lost (no reply received)
/// </summary>
public class DatabasePausedMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<DatabasePausedMiddleware> _logger;

    // Codigos de MySQL que sugieren "BD no disponible temporalmente"
    // (NO incluimos 1045 Access denied: eso es config rota, no transitorio).
    private static readonly HashSet<int> CodigosBdNoDisponible = new()
    {
        1042,  // Can't get hostname
        1043,  // Bad handshake
        1053,  // Server shutdown
        1129,  // Host blocked
        2002,  // Can't connect (Unix socket)
        2003,  // Can't connect (TCP)
        2006,  // Server has gone away
        2013,  // Lost connection during query
        2055,  // Connection lost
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
        catch (MySqlException ex) when (CodigosBdNoDisponible.Contains(ex.Number))
        {
            _logger.LogWarning(ex,
                "MySQL no disponible (codigo {Numero}). Redirigiendo a pagina de espera.",
                ex.Number);
            if (!context.Response.HasStarted)
            {
                context.Response.Redirect($"/Home/DatabaseWakingUp?from={Uri.EscapeDataString(context.Request.Path + context.Request.QueryString)}");
            }
        }
        // Caso wrapper: a veces MySqlException viene envuelto en otra excepcion
        catch (Exception ex) when (
            ex.InnerException is MySqlException inner && CodigosBdNoDisponible.Contains(inner.Number))
        {
            _logger.LogWarning(ex,
                "MySQL no disponible (codigo interno {Numero}). Redirigiendo a pagina de espera.",
                ((MySqlException)ex.InnerException!).Number);
            if (!context.Response.HasStarted)
            {
                context.Response.Redirect($"/Home/DatabaseWakingUp?from={Uri.EscapeDataString(context.Request.Path + context.Request.QueryString)}");
            }
        }
    }
}

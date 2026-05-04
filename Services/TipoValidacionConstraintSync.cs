// Archivo: Services/TipoValidacionConstraintSync.cs
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using ProyectoExcel.Models.DAO;

namespace ProyectoExcel.Services;

public class TipoValidacionConstraintSync
{
    private readonly DbConnection _db;
    private readonly ILogger<TipoValidacionConstraintSync> _logger;

    public TipoValidacionConstraintSync(DbConnection db, ILogger<TipoValidacionConstraintSync> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task SincronizarAsync(CancellationToken cancellationToken = default)
    {
        // ELIMINADA LA LÓGICA ANTI-ZOMBIE DE LA BASE DE DATOS.
        // Ya no se crearán ni actualizarán los CHECK constraints.
        _logger.LogInformation("Sincronización de constraints desactivada por diseño.");
        await Task.CompletedTask;
    }

    // Puedes borrar el resto de métodos privados (SincronizarConstraintAsync)
}
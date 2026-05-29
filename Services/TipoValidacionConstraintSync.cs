// Archivo: Services/TipoValidacionConstraintSync.cs
using Microsoft.Extensions.Logging;
using ProyectoExcel.Models.DAO;

namespace ProyectoExcel.Services;

/// <summary>
/// Sincroniza al arrancar la aplicacion los CHECK constraints de las tablas
/// ReglasValidacion / ReglasCategoria / ReglasComentario con la lista de
/// tipos registrados en TipoReglaMetadata.
///
/// ESTADO: DESACTIVADO POR DISEÑO. <see cref="SincronizarAsync"/> es un no-op.
///
/// La implementacion privada del sync (ALTER TABLE ... ADD CONSTRAINT con
/// fallback WITH NOCHECK) se conservaba como referencia para el caso de
/// SQL Server. En la migracion a MySQL se ha retirado porque:
///   - MySQL maneja los CHECK constraints de forma menos flexible que SQL Server
///     (no soporta WITH NOCHECK como bypass de validacion historica).
///   - La logica especifica del SqlException 547 no aplica.
///   - El metodo publico siempre estuvo desactivado, asi que no se rompe nada.
///
/// Si en el futuro se quiere reactivar para MySQL, los CHECK constraints se
/// crean con: ALTER TABLE X ADD CONSTRAINT name CHECK (col IN (...));
/// Si hay filas que violan el constraint, MySQL falla la operacion (no hay
/// equivalente a WITH NOCHECK); habria que purgar las filas primero.
/// </summary>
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
        _logger.LogInformation("Sincronización de constraints desactivada por diseño.");
        await Task.CompletedTask;
    }
}

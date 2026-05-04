using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using ProyectoExcel.Models.DAO;

namespace ProyectoExcel.Services;

/// <summary>
/// Sincroniza al arrancar la aplicacion los CHECK constraints de las tablas
/// ReglasValidacion / ReglasCategoria / ReglasComentario con la lista de
/// tipos registrados en TipoReglaMetadata.
///
/// Objetivo: cuando un dev anade un tipo nuevo en codigo, el constraint en
/// BD se actualiza automaticamente al desplegar. El dev no necesita ejecutar
/// SQL manualmente y los managers no encuentran errores de "INSERT entro en
/// conflicto con CHECK" por listas desincronizadas.
///
/// Estrategia frente a errores:
///  1. Se intenta WITH CHECK (estricto). Si pasa, perfecto.
///  2. Si hay filas que no cumplen (tipos no registrados), cae a WITH NOCHECK
///     y deja un warning en log. La proteccion para nuevos INSERTs sigue
///     activa; las filas conflictivas se pueden listar con el script
///     SQL/LimpiarTiposObsoletos.sql.
///  3. Cualquier otro error (permisos, BD inaccesible) NO crashea la app:
///     se loggea como error y se sigue arrancando. La validacion en codigo
///     (anti-zombie en los endpoints Crear*) sigue protegiendo.
///
/// Requisito de permisos: el usuario/Managed Identity de la app necesita
/// ALTER sobre las 3 tablas. Si no lo tiene, esta sincronizacion falla con
/// "permission denied" en logs (visible) sin bloquear la app.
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
        try
        {
            using var conn = _db.GetConnection();
            await conn.OpenAsync(cancellationToken);

            await SincronizarConstraintAsync(conn,
                "ReglasValidacion", "CK_ReglasValidacion_TipoValidacion",
                TipoReglaMetadata.TiposGenerales, cancellationToken);

            await SincronizarConstraintAsync(conn,
                "ReglasCategoria", "CK_ReglasCategoria_TipoValidacion",
                TipoReglaMetadata.TiposCategoria, cancellationToken);

            await SincronizarConstraintAsync(conn,
                "ReglasComentario", "CK_ReglasComentario_TipoValidacion",
                TipoReglaMetadata.TiposComentario, cancellationToken);

            _logger.LogInformation(
                "Sincronizacion de CHECK constraints completada: ReglasValidacion ({G}), ReglasCategoria ({C}), ReglasComentario ({M})",
                TipoReglaMetadata.TiposGenerales.Count(),
                TipoReglaMetadata.TiposCategoria.Count(),
                TipoReglaMetadata.TiposComentario.Count());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Fallo sincronizando CHECK constraints. La app sigue funcional pero la BD podria aceptar tipos invalidos hasta que se corrija (permisos, conectividad, etc.).");
        }
    }

    private async Task SincronizarConstraintAsync(
        SqlConnection conn,
        string tabla,
        string constraintName,
        IEnumerable<string> tipos,
        CancellationToken cancellationToken)
    {
        var lista = tipos.ToList();
        if (lista.Count == 0)
        {
            _logger.LogWarning("Tabla {Tabla}: sin tipos registrados, se omite la sincronizacion del constraint.", tabla);
            return;
        }

        // Construye la clausula IN. tabla y constraintName son literales del
        // codigo (no entrada de usuario); los valores de tipos vienen de
        // TipoReglaMetadata (estatico). Aun asi escapamos comillas simples
        // por si en el futuro algun tipo las incluyera.
        var listaSql = string.Join(", ", lista.Select(t => $"'{t.Replace("'", "''")}'"));

        // 1. DROP del constraint anterior (si existe). Permite que el sync
        //    sea idempotente y absorba cambios en la lista de tipos.
        var dropSql = $@"
            IF EXISTS (
                SELECT 1 FROM sys.check_constraints
                WHERE name = N'{constraintName}'
                  AND parent_object_id = OBJECT_ID(N'dbo.{tabla}')
            )
            BEGIN
                ALTER TABLE dbo.{tabla} DROP CONSTRAINT {constraintName};
            END";
        using (var dropCmd = new SqlCommand(dropSql, conn))
        {
            await dropCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        // 2. ADD WITH CHECK (estricto). Si hay filas que no cumplen, el
        //    SqlException 547 nos lleva al fallback con WITH NOCHECK.
        var addWithCheckSql = $@"
            ALTER TABLE dbo.{tabla}
            WITH CHECK
            ADD CONSTRAINT {constraintName}
            CHECK (TipoValidacion IN ({listaSql}));";

        try
        {
            using var addCmd = new SqlCommand(addWithCheckSql, conn);
            await addCmd.ExecuteNonQueryAsync(cancellationToken);
            _logger.LogDebug("{Tabla}: constraint {Name} aplicado WITH CHECK con {N} tipos.", tabla, constraintName, lista.Count);
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            // Conflicto con datos existentes (tipos no registrados). Caemos a
            // NOCHECK para no bloquear el arranque; los nuevos INSERTs siguen
            // validados.
            _logger.LogWarning(ex,
                "{Tabla}: existen filas con TipoValidacion no registrado. Constraint aplicado WITH NOCHECK. Usa SQL/LimpiarTiposObsoletos.sql para listarlas o purgarlas.",
                tabla);

            var addNoCheckSql = $@"
                ALTER TABLE dbo.{tabla}
                WITH NOCHECK
                ADD CONSTRAINT {constraintName}
                CHECK (TipoValidacion IN ({listaSql}));";
            using var fallbackCmd = new SqlCommand(addNoCheckSql, conn);
            await fallbackCmd.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}

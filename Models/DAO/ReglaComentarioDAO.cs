using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using ProyectoExcel.Services;

namespace ProyectoExcel.Models.DAO;

/// <summary>
/// DAO para la tabla ReglasComentario. CRUD completo + reorder.
///
/// Cada operacion de escritura llama al <see cref="CacheInvalidator"/> para
/// evictar las entradas <c>CmtApi_*</c> cacheadas por el validador. Sin
/// esta invalidacion, los comentarios validados en los ultimos 10 min
/// seguirian mostrando resultados con la regla vieja hasta que caduque el
/// TTL.
///
/// La rama Lira_pruebas mantiene una tabla espejo <c>ReglasComentarioTemp</c>
/// que el motor C# usa para el cross-check de empresa via WBS (CMT-005..008).
/// El toggle activo/inactivo se propaga a ambas tablas para que la API Python
/// y el motor C# vean el mismo estado.
/// </summary>
public class ReglaComentarioDAO
{
    private readonly DbConnection _db;
    private readonly ILogger<ReglaComentarioDAO> _logger;
    private readonly CacheInvalidator _invalidator;

    public ReglaComentarioDAO(DbConnection db, ILogger<ReglaComentarioDAO> logger, CacheInvalidator invalidator)
    {
        _db = db;
        _logger = logger;
        _invalidator = invalidator;
    }

    public Task<List<ReglaComentario>> ObtenerTodasAsync() => LeerReglasAsync("ReglasComentario");

    /// <summary>
    /// Lee las reglas de comentario desde la tabla TEMPORAL (duplicado que
    /// incluye CMT-005 y CMT-006 para el cross-check, sin afectar la tabla
    /// que consume la API Python).
    /// </summary>
    public Task<List<ReglaComentario>> ObtenerTodasDesdeTempAsync() => LeerReglasAsync("ReglasComentarioTemp");

    private async Task<List<ReglaComentario>> LeerReglasAsync(string tabla)
    {
        var reglas = new List<ReglaComentario>();

        // Solo permitimos los dos nombres conocidos para evitar inyeccion.
        if (tabla != "ReglasComentario" && tabla != "ReglasComentarioTemp")
            throw new ArgumentException("Tabla de reglas no reconocida", nameof(tabla));

        var query = $@"
            SELECT IdReglaComentario, Codigo, Campo, Tabla, Severidad, Descripcion,
                   TipoValidacion, Parametro1, Parametro2, Activa, Orden
            FROM {tabla}
            ORDER BY Orden";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
            reglas.Add(Mapear(reader));

        return reglas;
    }

    public async Task<ReglaComentario?> ObtenerPorIdAsync(int idRegla)
    {
        const string query = @"
            SELECT IdReglaComentario, Codigo, Campo, Tabla, Severidad, Descripcion,
                   TipoValidacion, Parametro1, Parametro2, Activa, Orden
            FROM ReglasComentario
            WHERE IdReglaComentario = @IdRegla";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Mapear(reader) : null;
    }

    public async Task<int> CrearAsync(ReglaComentario regla)
    {
        const string sql = AuditContextMarker.SetSql + @"
            INSERT INTO ReglasComentario
                (Codigo, Campo, Tabla, Severidad, Descripcion, TipoValidacion,
                 Parametro1, Parametro2, Activa, Orden)
            OUTPUT INSERTED.IdReglaComentario
            VALUES
                (@Codigo, @Campo, @Tabla, @Severidad, @Descripcion, @TipoValidacion,
                 @Parametro1, @Parametro2, @Activa,
                 CASE WHEN @Orden = 0
                      THEN ISNULL((SELECT MAX(Orden) FROM ReglasComentario), 0) + 1
                      ELSE @Orden END);";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@Codigo", regla.Codigo ?? string.Empty);
        cmd.Parameters.AddWithValue("@Campo", regla.Campo ?? string.Empty);
        cmd.Parameters.AddWithValue("@Tabla", regla.Tabla ?? string.Empty);
        cmd.Parameters.AddWithValue("@Severidad", regla.Severidad ?? "WARNING");
        cmd.Parameters.AddWithValue("@Descripcion", regla.Descripcion ?? string.Empty);
        cmd.Parameters.AddWithValue("@TipoValidacion", regla.TipoValidacion ?? string.Empty);
        cmd.Parameters.AddWithValue("@Parametro1",
            string.IsNullOrWhiteSpace(regla.Parametro1) ? DBNull.Value : (object)regla.Parametro1);
        cmd.Parameters.AddWithValue("@Parametro2",
            string.IsNullOrWhiteSpace(regla.Parametro2) ? DBNull.Value : (object)regla.Parametro2);
        cmd.Parameters.AddWithValue("@Activa", regla.Activa);
        cmd.Parameters.AddWithValue("@Orden", regla.Orden);

        var idGenerado = (int)(await cmd.ExecuteScalarAsync() ?? 0);
        if (idGenerado > 0) _invalidator.InvalidateCmtApi();
        return idGenerado;
    }

    public async Task<ReglaComentario?> EliminarAsync(int idRegla)
    {
        var regla = await ObtenerPorIdAsync(idRegla);
        if (regla == null) return null;

        const string sql = AuditContextMarker.SetSql + "DELETE FROM ReglasComentario WHERE IdReglaComentario = @IdRegla";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        var filas = await cmd.ExecuteNonQueryAsync();
        if (filas > 0) _invalidator.InvalidateCmtApi();
        return filas > 0 ? regla : null;
    }

    /// <summary>
    /// Activa o desactiva una regla de comentario. Actualiza tanto la tabla
    /// original (que consume la API Python) como la copia temporal (que usa
    /// el motor C# de cross-check) e invalida la cache del validador para
    /// que el cambio surta efecto sin esperar al TTL.
    /// </summary>
    public async Task<bool> ActualizarActivaAsync(int idRegla, bool activa)
    {
        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        // 1) Actualizar tabla original y recuperar el Codigo para propagar a la Temp
        string? codigo;
        const string sqlOriginal = AuditContextMarker.SetSql + @"
            UPDATE ReglasComentario SET Activa = @Activa
            OUTPUT inserted.Codigo
            WHERE IdReglaComentario = @IdRegla";

        using (var cmd = new SqlCommand(sqlOriginal, connection))
        {
            cmd.Parameters.AddWithValue("@Activa", activa);
            cmd.Parameters.AddWithValue("@IdRegla", idRegla);
            codigo = (string?)await cmd.ExecuteScalarAsync();
        }

        if (string.IsNullOrEmpty(codigo))
            return false;

        // 2) Propagar a la copia temporal por Codigo (los IDs pueden diferir
        //    porque son IDENTITY independientes en cada tabla).
        const string sqlTemp = "UPDATE ReglasComentarioTemp SET Activa = @Activa WHERE Codigo = @Codigo";
        using (var cmd = new SqlCommand(sqlTemp, connection))
        {
            cmd.Parameters.AddWithValue("@Activa", activa);
            cmd.Parameters.AddWithValue("@Codigo", codigo);
            await cmd.ExecuteNonQueryAsync();
        }

        _invalidator.InvalidateCmtApi();
        return true;
    }

    public async Task<bool> ActualizarSeveridadAsync(int idRegla, string severidad)
    {
        const string sql = AuditContextMarker.SetSql + "UPDATE ReglasComentario SET Severidad = @Severidad WHERE IdReglaComentario = @IdRegla";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@Severidad", severidad);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        var filas = await cmd.ExecuteNonQueryAsync();
        if (filas > 0) _invalidator.InvalidateCmtApi();
        return filas > 0;
    }

    public async Task<bool> ActualizarParametrosAsync(int idRegla, string? parametro1, string? parametro2)
    {
        const string sql = AuditContextMarker.SetSql + @"
            UPDATE ReglasComentario
            SET Parametro1 = @P1, Parametro2 = @P2
            WHERE IdReglaComentario = @IdRegla";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@P1",
            string.IsNullOrWhiteSpace(parametro1) ? DBNull.Value : parametro1);
        cmd.Parameters.AddWithValue("@P2",
            string.IsNullOrWhiteSpace(parametro2) ? DBNull.Value : parametro2);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        var filas = await cmd.ExecuteNonQueryAsync();
        if (filas > 0) _invalidator.InvalidateCmtApi();
        return filas > 0;
    }

    public async Task<int> ActualizarOrdenBatchAsync(IDictionary<int, int> nuevosOrdenes)
    {
        if (nuevosOrdenes.Count == 0) return 0;

        using var connection = _db.GetConnection();
        await connection.OpenAsync();
        using var tx = (SqlTransaction)await connection.BeginTransactionAsync();

        var filas = 0;
        try
        {
            const string sql = AuditContextMarker.SetSql + "UPDATE ReglasComentario SET Orden = @Orden WHERE IdReglaComentario = @IdRegla";
            foreach (var (id, orden) in nuevosOrdenes)
            {
                using var cmd = new SqlCommand(sql, connection, tx);
                cmd.Parameters.AddWithValue("@Orden", orden);
                cmd.Parameters.AddWithValue("@IdRegla", id);
                filas += await cmd.ExecuteNonQueryAsync();
            }
            await tx.CommitAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Fallo en reorden batch de ReglasComentario ({Cantidad} filas); rollback aplicado",
                nuevosOrdenes.Count);
            await tx.RollbackAsync();
            throw;
        }

        if (filas > 0) _invalidator.InvalidateCmtApi();
        return filas;
    }

    private static ReglaComentario Mapear(SqlDataReader reader)
    {
        return new ReglaComentario
        {
            IdReglaComentario = reader.GetInt32(0),
            Codigo = reader.GetString(1),
            Campo = reader.GetString(2),
            Tabla = reader.GetString(3),
            Severidad = reader.GetString(4),
            Descripcion = reader.GetString(5),
            TipoValidacion = reader.GetString(6),
            Parametro1 = reader.IsDBNull(7) ? null : reader.GetString(7),
            Parametro2 = reader.IsDBNull(8) ? null : reader.GetString(8),
            Activa = reader.GetBoolean(9),
            Orden = reader.GetInt32(10)
        };
    }
}

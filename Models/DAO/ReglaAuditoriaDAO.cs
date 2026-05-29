using MySqlConnector;

namespace ProyectoExcel.Models.DAO;

/// <summary>
/// DAO de la tabla ReglasAuditoria. Todas las operaciones de escritura sobre
/// reglas generales, de categoria o de comentarios escriben un registro aqui.
/// </summary>
public class ReglaAuditoriaDAO
{
    private readonly DbConnection _db;

    public ReglaAuditoriaDAO(DbConnection db)
    {
        _db = db;
    }

    public async Task RegistrarAsync(
        string tablaRegla,
        int? idReglaOrigen,
        string? codigo,
        string accion,
        int? managerId,
        string? managerName,
        string? valoresAntes,
        string? valoresDespues,
        string? razonCambio = null)
    {
        const string sql = @"
            INSERT INTO ReglasAuditoria
                (TablaRegla, IdReglaOrigen, Codigo, Accion, ManagerID, ManagerName,
                 ValoresAntes, ValoresDespues, RazonCambio)
            VALUES
                (@TablaRegla, @IdReglaOrigen, @Codigo, @Accion, @ManagerID, @ManagerName,
                 @ValoresAntes, @ValoresDespues, @RazonCambio);";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@TablaRegla", tablaRegla);
        cmd.Parameters.AddWithValue("@IdReglaOrigen", (object?)idReglaOrigen ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Codigo", (object?)codigo ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Accion", accion);
        cmd.Parameters.AddWithValue("@ManagerID", (object?)managerId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ManagerName", (object?)managerName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ValoresAntes", (object?)valoresAntes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ValoresDespues", (object?)valoresDespues ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@RazonCambio", (object?)razonCambio ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Devuelve las ultimas N entradas de auditoria, opcionalmente filtradas
    /// por tabla. Se usa para mostrar un historial en la UI.
    /// MySQL usa LIMIT en lugar del TOP (N) de SQL Server.
    /// </summary>
    public async Task<List<ReglaAuditoria>> ObtenerRecientesAsync(int limite = 100, string? tablaRegla = null)
    {
        var lista = new List<ReglaAuditoria>();

        var sql = @"
            SELECT IdAuditoria, TablaRegla, IdReglaOrigen, Codigo, Accion,
                   ManagerID, ManagerName, ValoresAntes, ValoresDespues, FechaAccion,
                   RazonCambio
            FROM ReglasAuditoria";

        if (!string.IsNullOrWhiteSpace(tablaRegla))
            sql += " WHERE TablaRegla = @TablaRegla";

        sql += " ORDER BY FechaAccion DESC LIMIT @Limite";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new MySqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@Limite", limite);
        if (!string.IsNullOrWhiteSpace(tablaRegla))
            cmd.Parameters.AddWithValue("@TablaRegla", tablaRegla);

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lista.Add(new ReglaAuditoria
            {
                IdAuditoria = reader.GetInt32(0),
                TablaRegla = reader.GetString(1),
                IdReglaOrigen = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                Codigo = reader.IsDBNull(3) ? null : reader.GetString(3),
                Accion = reader.GetString(4),
                ManagerID = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                ManagerName = reader.IsDBNull(6) ? null : reader.GetString(6),
                ValoresAntes = reader.IsDBNull(7) ? null : reader.GetString(7),
                ValoresDespues = reader.IsDBNull(8) ? null : reader.GetString(8),
                FechaAccion = reader.GetDateTime(9),
                RazonCambio = reader.IsDBNull(10) ? null : reader.GetString(10)
            });
        }

        return lista;
    }
}

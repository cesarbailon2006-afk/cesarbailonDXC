using Microsoft.Data.SqlClient;

namespace ProyectoExcel.Models.DAO;

/// <summary>
/// DAO para leer los Request Subtypes validos desde la tabla SubtiposValidos en Azure SQL.
/// Reemplaza la lista hardcodeada en Lista_subtype.cs.
/// </summary>
public class SubtipoValidoDAO
{
    private readonly DbConnection _db;

    public SubtipoValidoDAO(DbConnection db)
    {
        _db = db;
    }

    /// <summary>
    /// Obtiene todos los codigos de subtipos activos como un HashSet para busqueda O(1).
    /// </summary>
    public async Task<HashSet<string>> ObtenerSubtiposActivosAsync()
    {
        var subtipos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        const string query = @"
            SELECT Codigo
            FROM SubtiposValidos
            WHERE Activo = 1";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            subtipos.Add(reader.GetString(0));
        }

        return subtipos;
    }

    /// <summary>
    /// Verifica si un subtipo especifico es valido (existe y esta activo).
    /// </summary>
    public async Task<bool> EsSubtipoValidoAsync(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return false;

        const string query = @"
            SELECT COUNT(1)
            FROM SubtiposValidos
            WHERE Codigo = @Codigo AND Activo = 1";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@Codigo", codigo.Trim());

        var count = (int)await cmd.ExecuteScalarAsync()!;
        return count > 0;
    }

    /// <summary>
    /// Obtiene la informacion completa de un subtipo (con categoria, turno, festivo).
    /// Retorna null si no existe.
    /// </summary>
    public async Task<SubtipoValido?> ObtenerSubtipoAsync(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return null;

        const string query = @"
            SELECT IdSubtipo, Codigo, Categoria, Turno, EsFestivo, EsFinDeSemana, Activo
            FROM SubtiposValidos
            WHERE Codigo = @Codigo AND Activo = 1";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@Codigo", codigo.Trim());
        using var reader = await cmd.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            return new SubtipoValido
            {
                IdSubtipo = reader.GetInt32(0),
                Codigo = reader.GetString(1),
                Categoria = reader.IsDBNull(2) ? null : reader.GetString(2),
                Turno = reader.IsDBNull(3) ? null : reader.GetString(3),
                EsFestivo = reader.GetBoolean(4),
                EsFinDeSemana = reader.GetBoolean(5),
                Activo = reader.GetBoolean(6)
            };
        }

        return null;
    }
}

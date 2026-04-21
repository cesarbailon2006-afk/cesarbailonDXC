using Microsoft.Data.SqlClient;

namespace ProyectoExcel.Models.DAO;

public class ReglaComentarioDAO
{
    private readonly DbConnection _db;

    public ReglaComentarioDAO(DbConnection db)
    {
        _db = db;
    }

    public async Task<List<ReglaComentario>> ObtenerTodasAsync()
    {
        var reglas = new List<ReglaComentario>();

        const string query = @"
            SELECT IdReglaComentario, Codigo, Campo, Tabla, Severidad, Descripcion,
                   TipoValidacion, Parametro1, Parametro2, Activa, Orden
            FROM ReglasComentario
            ORDER BY Orden";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            reglas.Add(new ReglaComentario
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
            });
        }

        return reglas;
    }

    /// <summary>
    /// Activa o desactiva una regla de comentario.
    /// </summary>
    public async Task<bool> ActualizarActivaAsync(int idRegla, bool activa)
    {
        const string sql = "UPDATE ReglasComentario SET Activa = @Activa WHERE IdReglaComentario = @IdRegla";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@Activa", activa);
        cmd.Parameters.AddWithValue("@IdRegla", idRegla);

        var filas = await cmd.ExecuteNonQueryAsync();
        return filas > 0;
    }
}

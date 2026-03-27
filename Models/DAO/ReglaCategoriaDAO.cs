using Microsoft.Data.SqlClient;

namespace ProyectoExcel.Models.DAO;

/// <summary>
/// DAO para leer las reglas de validacion por categoria desde la tabla ReglasCategoria.
/// Estas reglas se aplican segun el tipo de subtipo (ON_CALL, INTERVENCION, etc.).
/// </summary>
public class ReglaCategoriaDAO
{
    private readonly DbConnection _db;

    public ReglaCategoriaDAO(DbConnection db)
    {
        _db = db;
    }

    /// <summary>
    /// Obtiene todas las reglas activas para una categoria especifica.
    /// </summary>
    public async Task<List<ReglaCategoria>> ObtenerReglasPorCategoriaAsync(string categoria)
    {
        var reglas = new List<ReglaCategoria>();

        const string query = @"
            SELECT IdReglaCategoria, Categoria, TipoValidacion, Severidad, Descripcion,
                   Parametro1, Parametro2, AplicaATurno, Activa, Orden
            FROM ReglasCategoria
            WHERE Activa = 1 AND Categoria = @Categoria
            ORDER BY Orden";

        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@Categoria", categoria);
        using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            reglas.Add(new ReglaCategoria
            {
                IdReglaCategoria = reader.GetInt32(0),
                Categoria = reader.GetString(1),
                TipoValidacion = reader.GetString(2),
                Severidad = reader.GetString(3),
                Descripcion = reader.GetString(4),
                Parametro1 = reader.IsDBNull(5) ? null : reader.GetString(5),
                Parametro2 = reader.IsDBNull(6) ? null : reader.GetString(6),
                AplicaATurno = reader.IsDBNull(7) ? null : reader.GetString(7),
                Activa = reader.GetBoolean(8),
                Orden = reader.GetInt32(9)
            });
        }

        return reglas;
    }
}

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
            SELECT IdReglaCategoria, Codigo, Categoria, TipoValidacion, Severidad, Descripcion,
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
                Codigo = reader.GetString(1),
                Categoria = reader.GetString(2),
                TipoValidacion = reader.GetString(3),
                Severidad = reader.GetString(4),
                Descripcion = reader.GetString(5),
                Parametro1 = reader.IsDBNull(6) ? null : reader.GetString(6),
                Parametro2 = reader.IsDBNull(7) ? null : reader.GetString(7),
                AplicaATurno = reader.IsDBNull(8) ? null : reader.GetString(8),
                Activa = reader.GetBoolean(9),
                Orden = reader.GetInt32(10)
            });
        }

        return reglas;
    }
}

using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;

namespace ProyectoExcel.Models.DAO;

public class ReglaComentarioDAO
{
    private readonly DbConnection _db;
    private readonly IMemoryCache _cache;

    // Clave que usa Validador_solicitud para cachear las reglas de comentario
    // leidas desde ReglasComentarioTemp. Debe invalidarse cuando se cambia
    // Activa para que el cambio surta efecto inmediato.
    private const string CacheKeyValidador = "ReglasComentarioTempActivas";

    public ReglaComentarioDAO(DbConnection db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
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
    /// Activa o desactiva una regla de comentario. Actualiza tanto la tabla
    /// original (que consume la API Python) como la copia temporal (que usa
    /// el motor C# de cross-check) y invalida la cache del validador para
    /// que el cambio surta efecto sin esperar al TTL.
    /// </summary>
    public async Task<bool> ActualizarActivaAsync(int idRegla, bool activa)
    {
        using var connection = _db.GetConnection();
        await connection.OpenAsync();

        // 1) Actualizar tabla original y recuperar el Codigo para propagar a la Temp
        string? codigo;
        const string sqlOriginal = @"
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

        _cache.Remove(CacheKeyValidador);
        return true;
    }
}

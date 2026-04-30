using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using ProyectoExcel.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class ReglaComentarioDAO
    {
        private readonly DbConnection _db;
        private readonly IMemoryCache _cache;
        private const string CacheKey = "reglas_comentario";

        public ReglaComentarioDAO(DbConnection db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        public async Task<List<ReglaComentario>> ObtenerReglasActivasAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                var reglas = new List<ReglaComentario>();

                using var conexion = _db.GetConnection();
                await conexion.OpenAsync();

                var sql = @"SELECT IdReglaComentario, Codigo, Campo, Tabla, Severidad, 
                                   Descripcion, TipoValidacion, Parametro1, Parametro2, Activa, Orden 
                            FROM ReglasComentario WHERE Activa = 1 ORDER BY Orden";

                using var cmd = new SqlCommand(sql, conexion);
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
            }) ?? new List<ReglaComentario>();
        }
    }
}

using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class EstadisticasDAO
    {
        private readonly DbConnection _db;

        public EstadisticasDAO(DbConnection db)
        {
            _db = db;
        }

        public async Task<Dictionary<string, int>> ObtenerEvolucionMensualAsync(int idEmpleado, DateTime desde, DateTime hasta, string categoria)
        {
            var resultados = new Dictionary<string, int>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT 
                    FORMAT(d.FechaInicio, 'yyyy-MM') AS Mes,
                    COUNT(*) AS Cantidad
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.IdEmpleado = @idEmpleado 
                  AND d.FechaInicio >= @desde 
                  AND d.FechaInicio <= @hasta
                  AND sv.Categoria LIKE '%' + @categoria + '%'
                  AND s.Validada = 1
                GROUP BY FORMAT(d.FechaInicio, 'yyyy-MM')
                ORDER BY FORMAT(d.FechaInicio, 'yyyy-MM')";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@categoria", categoria);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                resultados[reader.GetString(0)] = reader.GetInt32(1);
            }

            return resultados;
        }

        // Extrae la lista de comentarios para mandarlos a la IA
        public async Task<List<string>> ObtenerComentariosPorCategoriaAsync(int idEmpleado, DateTime desde, DateTime hasta, string categoria)
        {
            var comentarios = new List<string>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
                SELECT ISNULL(d.CommentsNotes, '')
                FROM Solicitudes s
                INNER JOIN DetalleSolicitud d ON s.IdSolicitud = d.IdSolicitud
                INNER JOIN SubtiposValidos sv ON s.IdSubtipo = sv.IdSubtipo
                WHERE s.IdEmpleado = @idEmpleado 
                  AND d.FechaInicio >= @desde 
                  AND d.FechaInicio <= @hasta
                  AND sv.Categoria LIKE '%' + @categoria + '%'
                  AND s.Validada = 1";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);
            cmd.Parameters.AddWithValue("@categoria", categoria);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                comentarios.Add(reader.GetString(0));
            }

            return comentarios;
        }
    }
}
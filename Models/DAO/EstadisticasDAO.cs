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

        // Obtiene el conteo de una categoría específica (ON_CALL o INTERVENCION) por mes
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
                  AND sv.Categoria = @categoria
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

        // Obtiene todos los comentarios de las intervenciones en un rango de fechas
        public async Task<List<string>> ObtenerComentariosIntervencionesAsync(int idEmpleado, DateTime desde, DateTime hasta)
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
                  AND sv.Categoria = 'INTERVENCION'
                  AND s.Validada = 1";

            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@idEmpleado", idEmpleado);
            cmd.Parameters.AddWithValue("@desde", desde);
            cmd.Parameters.AddWithValue("@hasta", hasta);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var texto = reader.GetString(0);
                if (!string.IsNullOrWhiteSpace(texto))
                {
                    comentarios.Add(texto);
                }
                else
                {
                    // Si el comentario está vacío, lo metemos como vacío para contar la intervención como "Sin detectar"
                    comentarios.Add("");
                }
            }

            return comentarios;
        }
    }
}
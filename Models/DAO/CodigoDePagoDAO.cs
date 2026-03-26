using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class CodigoDePagoDAO
    {
        private readonly DbConnection _db;
        public CodigoDePagoDAO(DbConnection db) { _db = db; }

        public async Task InsertarListaAsync(List<CodigoDePago> codigos)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            foreach (var cp in codigos)
            {
                var sql = @"
                    IF NOT EXISTS (SELECT 1 FROM CodigosDePago WHERE Codigo = @codigo)
                        INSERT INTO CodigosDePago (Codigo) VALUES (@codigo);
                    SELECT IdCodigoDePago FROM CodigosDePago WHERE Codigo = @codigo;";

                using var cmd = new SqlCommand(sql, conexion);
                cmd.Parameters.AddWithValue("@codigo", cp.Codigo);

                cp.IdCodigoDePago = (int)await cmd.ExecuteScalarAsync();
            }
        }

        public async Task<List<CodigoDePago>> ObtenerTodosAsync()
        {
            var lista = new List<CodigoDePago>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT IdCodigoDePago, Codigo FROM CodigosDePago ORDER BY Codigo";
            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                lista.Add(new CodigoDePago
                {
                    IdCodigoDePago = reader.GetInt32(0),
                    Codigo = reader.GetString(1)
                });
            }
            return lista;
        }
    }
}
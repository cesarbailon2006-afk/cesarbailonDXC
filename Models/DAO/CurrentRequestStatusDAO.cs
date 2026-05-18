using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO de la tabla CurrentRequestStatus (catalogo de estados de solicitud).
    /// Carga masiva idempotente y lectura simple para los selects del UI.
    /// </summary>
    public class CurrentRequestStatusDAO
    {
        private readonly DbConnection _db;
        public CurrentRequestStatusDAO(DbConnection db) { _db = db; }

        /// <summary>
        /// Inserta una lista de estados en transaccion propia (idempotente).
        /// </summary>
        public async Task InsertarListaAsync(List<CurrentRequestStatus> estados)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            using var tx = (SqlTransaction)await conexion.BeginTransactionAsync();
            try { await InsertarListaAsync(estados, conexion, tx); await tx.CommitAsync(); }
            catch { await tx.RollbackAsync(); throw; }
        }

        /// <summary>
        /// Variante con transaccion externa. Cada estado se inserta solo si no
        /// existe; en cualquier caso se rellena IdCurrentRequestStatus.
        /// </summary>
        public async Task InsertarListaAsync(List<CurrentRequestStatus> estados, SqlConnection conexion, SqlTransaction transaccion)
        {
            foreach (var est in estados)
            {
                var sql = @"
                    IF NOT EXISTS (SELECT 1 FROM CurrentRequestStatus WHERE Nombre = @nombre)
                        INSERT INTO CurrentRequestStatus (Nombre) VALUES (@nombre);
                    SELECT IdCurrentRequestStatus FROM CurrentRequestStatus WHERE Nombre = @nombre;";

                using var cmd = new SqlCommand(sql, conexion, transaccion);
                cmd.Parameters.AddWithValue("@nombre", est.Nombre);

                est.IdCurrentRequestStatus = (int)await cmd.ExecuteScalarAsync();
            }
        }

        /// <summary>
        /// Devuelve todos los estados ordenados alfabeticamente.
        /// </summary>
        public async Task<List<CurrentRequestStatus>> ObtenerTodosAsync()
        {
            var lista = new List<CurrentRequestStatus>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT IdCurrentRequestStatus, Nombre FROM CurrentRequestStatus ORDER BY Nombre";
            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                lista.Add(new CurrentRequestStatus
                {
                    IdCurrentRequestStatus = reader.GetInt32(0),
                    Nombre = reader.GetString(1)
                });
            }
            return lista;
        }
    }
}
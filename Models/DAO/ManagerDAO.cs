using Microsoft.Data.SqlClient;
using ProyectoExcel.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class ManagerDAO
    {
        private readonly DbConnection _db;

        public ManagerDAO(DbConnection db)
        {
            _db = db;
        }

        public async Task<List<Manager>> ObtenerTodosAsync()
        {
            var lista = new List<Manager>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT ManagerID, ManagerName, ManagerEmail FROM Managers ORDER BY ManagerName";
            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                lista.Add(new Manager
                {
                    ManagerID = reader.GetInt32(0),
                    ManagerName = reader.IsDBNull(1) ? null : reader.GetString(1),
                    ManagerEmail = reader.IsDBNull(2) ? null : reader.GetString(2)
                });
            }
            return lista;
        }

        public async Task<Manager?> ObtenerPorIdAsync(int id)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT ManagerID, ManagerName, ManagerEmail FROM Managers WHERE ManagerID = @id";
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", id);
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new Manager
                {
                    ManagerID = reader.GetInt32(0),
                    ManagerName = reader.IsDBNull(1) ? null : reader.GetString(1),
                    ManagerEmail = reader.IsDBNull(2) ? null : reader.GetString(2)
                };
            }
            return null;
        }

        public async Task<Manager?> ObtenerPorEmailAsync(string email)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT ManagerID, ManagerName, ManagerEmail FROM Managers WHERE ManagerEmail = @email";
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@email", email);
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new Manager
                {
                    ManagerID = reader.GetInt32(0),
                    ManagerName = reader.IsDBNull(1) ? null : reader.GetString(1),
                    ManagerEmail = reader.IsDBNull(2) ? null : reader.GetString(2)
                };
            }
            return null;
        }

        public async Task InsertarListaAsync(List<Manager> managers)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            using var tx = (SqlTransaction)await conexion.BeginTransactionAsync();
            try { await InsertarListaAsync(managers, conexion, tx); await tx.CommitAsync(); }
            catch { await tx.RollbackAsync(); throw; }
        }

        public async Task InsertarListaAsync(List<Manager> managers, SqlConnection conexion, SqlTransaction transaccion)
        {
            foreach (var m in managers)
            {
                var sql = "IF NOT EXISTS (SELECT 1 FROM Managers WHERE ManagerID = @id) INSERT INTO Managers (ManagerID, ManagerName, ManagerEmail) VALUES (@id, @nombre, @email)";
                using var cmd = new SqlCommand(sql, conexion, transaccion);
                cmd.Parameters.AddWithValue("@id", m.ManagerID);
                cmd.Parameters.AddWithValue("@nombre", m.ManagerName);
                cmd.Parameters.AddWithValue("@email", m.ManagerEmail);
                await cmd.ExecuteNonQueryAsync();
            }
        }
    }
}
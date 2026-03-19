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

        public async Task InsertarListaAsync(List<Manager> managers)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            foreach (var m in managers)
            {
                var sql = "IF NOT EXISTS (SELECT 1 FROM Managers WHERE ManagerID = @id) INSERT INTO Managers (ManagerID, ManagerName, ManagerEmail) VALUES (@id, @nombre, @email)";
                using var cmd = new SqlCommand(sql, conexion);
                cmd.Parameters.AddWithValue("@id", m.ManagerID);
                cmd.Parameters.AddWithValue("@nombre", m.ManagerName);
                cmd.Parameters.AddWithValue("@email", m.ManagerEmail);
                await cmd.ExecuteNonQueryAsync();
            }
        }
    }
}
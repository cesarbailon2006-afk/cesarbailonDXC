using MySqlConnector;
using ProyectoExcel.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    public class EmpleadoDAO
    {
        private readonly DbConnection _db;

        public EmpleadoDAO(DbConnection db)
        {
            _db = db;
        }

        public async Task InsertarListaAsync(List<Empleado> empleados)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            foreach (var e in empleados)
            {
                var sql = @"INSERT IGNORE INTO Empleados 
                    (IdEmpleado, NombreEmpleado, EmployeeEmail, CurrentEmployeePayrule, CurrentEmployeeAccrualProfile) 
                    VALUES (@id, @nombre, @email, @payrule, @accrual)";
                using var cmd = new MySqlCommand(sql, conexion);
                cmd.Parameters.AddWithValue("@id", e.IdEmpleado);
                cmd.Parameters.AddWithValue("@nombre", e.NombreEmpleado);
                cmd.Parameters.AddWithValue("@email", e.EmployeeEmail);
                cmd.Parameters.AddWithValue("@payrule", e.CurrentEmployeePayrule);
                cmd.Parameters.AddWithValue("@accrual", e.CurrentEmployeeAccrualProfile);
                await cmd.ExecuteNonQueryAsync();
            }
        }
    }
}
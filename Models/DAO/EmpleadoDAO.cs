using Microsoft.Data.SqlClient;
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
            using var tx = (SqlTransaction)await conexion.BeginTransactionAsync();
            try { await InsertarListaAsync(empleados, conexion, tx); await tx.CommitAsync(); }
            catch { await tx.RollbackAsync(); throw; }
        }

        public async Task InsertarListaAsync(List<Empleado> empleados, SqlConnection conexion, SqlTransaction transaccion)
        {
            foreach (var e in empleados)
            {
                var sql = @"IF NOT EXISTS (SELECT 1 FROM Empleados WHERE IdEmpleado = @id)
                    INSERT INTO Empleados
                    (IdEmpleado, NombreEmpleado, EmployeeEmail, CurrentEmployeePayrule, CurrentEmployeeAccrualProfile)
                    VALUES (@id, @nombre, @email, @payrule, @accrual)";
                using var cmd = new SqlCommand(sql, conexion, transaccion);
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
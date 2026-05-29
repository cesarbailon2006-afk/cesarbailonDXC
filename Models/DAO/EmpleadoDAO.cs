using MySqlConnector;
using ProyectoExcel.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO de la tabla Empleados (personas a las que se imputan solicitudes).
    /// Carga masiva idempotente desde Excel + lecturas para listados de
    /// Estadisticas y selectores del UI.
    /// </summary>
    public class EmpleadoDAO
    {
        private readonly DbConnection _db;

        public EmpleadoDAO(DbConnection db)
        {
            _db = db;
        }

        /// <summary>
        /// Inserta una lista de empleados en transaccion propia (idempotente).
        /// </summary>
        public async Task InsertarListaAsync(List<Empleado> empleados)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            using var tx = (MySqlTransaction)await conexion.BeginTransactionAsync();
            try { await InsertarListaAsync(empleados, conexion, tx); await tx.CommitAsync(); }
            catch { await tx.RollbackAsync(); throw; }
        }

        public async Task InsertarListaAsync(List<Empleado> empleados, MySqlConnection conexion, MySqlTransaction transaccion)
        {
            // IdEmpleado es la PK, asi que INSERT IGNORE es el patron mas limpio:
            // si la fila ya existe (mismo IdEmpleado) se ignora silenciosamente.
            foreach (var e in empleados)
            {
                var sql = @"INSERT IGNORE INTO Empleados
                    (IdEmpleado, NombreEmpleado, EmployeeEmail, CurrentEmployeePayrule, CurrentEmployeeAccrualProfile)
                    VALUES (@id, @nombre, @email, @payrule, @accrual)";
                using var cmd = new MySqlCommand(sql, conexion, transaccion);
                cmd.Parameters.AddWithValue("@id", e.IdEmpleado);
                cmd.Parameters.AddWithValue("@nombre", e.NombreEmpleado);
                cmd.Parameters.AddWithValue("@email", e.EmployeeEmail);
                cmd.Parameters.AddWithValue("@payrule", e.CurrentEmployeePayrule);
                cmd.Parameters.AddWithValue("@accrual", e.CurrentEmployeeAccrualProfile);
                await cmd.ExecuteNonQueryAsync();
            }
        }


        public async Task<List<Empleado>> ObtenerTodosAsync()
        {
            var lista = new List<Empleado>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT IdEmpleado, NombreEmpleado, EmployeeEmail, CurrentEmployeePayrule FROM Empleados ORDER BY NombreEmpleado";
            using var cmd = new MySqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                lista.Add(new Empleado
                {
                    IdEmpleado = reader.GetInt32(0),
                    NombreEmpleado = reader.IsDBNull(1) ? "" : reader.GetString(1),
                    EmployeeEmail = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    CurrentEmployeePayrule = reader.IsDBNull(3) ? "" : reader.GetString(3)
                });
            }
            return lista;
        }

        public async Task<List<Empleado>> ObtenerAprobados()
        {
            var lista = new List<Empleado>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = @"
        SELECT DISTINCT e.IdEmpleado,
                        e.NombreEmpleado,
                        e.EmployeeEmail,
                        e.CurrentEmployeePayrule
        FROM Empleados e
        WHERE EXISTS (
            SELECT 1
            FROM Solicitudes s
            WHERE s.IdEmpleado = e.IdEmpleado
              AND s.Validada = 1
        )
        ORDER BY e.NombreEmpleado";

            using var cmd = new MySqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                lista.Add(new Empleado
                {
                    IdEmpleado = reader.GetInt32(0),
                    NombreEmpleado = reader.IsDBNull(1) ? "" : reader.GetString(1),
                    EmployeeEmail = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    CurrentEmployeePayrule = reader.IsDBNull(3) ? "" : reader.GetString(3)
                });
            }

            return lista;
        }

        public async Task<Empleado?> ObtenerPorIdAsync(int idEmpleado)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT IdEmpleado, NombreEmpleado, EmployeeEmail, CurrentEmployeePayrule FROM Empleados WHERE IdEmpleado = @id";
            using var cmd = new MySqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@id", idEmpleado);
            using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return new Empleado
                {
                    IdEmpleado = reader.GetInt32(0),
                    NombreEmpleado = reader.IsDBNull(1) ? "" : reader.GetString(1),
                    EmployeeEmail = reader.IsDBNull(2) ? "" : reader.GetString(2),
                    CurrentEmployeePayrule = reader.IsDBNull(3) ? "" : reader.GetString(3)
                };
            }
            return null;
        }
    }
}

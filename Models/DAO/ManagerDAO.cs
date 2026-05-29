using MySqlConnector;
using ProyectoExcel.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO de la tabla Managers. Lecturas por id/email + carga masiva idempotente
    /// desde Excel/import. En esta rama (Practicas_DXC_primer_año) no se usa el
    /// flujo OIDC, asi que ObtenerPorEmailAsync sirve para resolucion manual.
    /// </summary>
    public class ManagerDAO
    {
        private readonly DbConnection _db;

        public ManagerDAO(DbConnection db)
        {
            _db = db;
        }

        /// <summary>
        /// Devuelve todos los managers ordenados por nombre.
        /// </summary>
        public async Task<List<Manager>> ObtenerTodosAsync()
        {
            var lista = new List<Manager>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT ManagerID, ManagerName, ManagerEmail FROM Managers ORDER BY ManagerName";
            using var cmd = new MySqlCommand(sql, conexion);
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

        /// <summary>
        /// Busca un manager por su ManagerID. Devuelve null si no existe.
        /// </summary>
        public async Task<Manager?> ObtenerPorIdAsync(int id)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT ManagerID, ManagerName, ManagerEmail FROM Managers WHERE ManagerID = @id";
            using var cmd = new MySqlCommand(sql, conexion);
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

        /// <summary>
        /// Busca un manager por su email corporativo. Devuelve null si no existe.
        /// </summary>
        public async Task<Manager?> ObtenerPorEmailAsync(string email)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT ManagerID, ManagerName, ManagerEmail FROM Managers WHERE ManagerEmail = @email";
            using var cmd = new MySqlCommand(sql, conexion);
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

        /// <summary>
        /// Inserta una lista de managers en una transaccion propia. Cada
        /// manager solo se inserta si su ManagerID no existe ya (idempotente).
        /// </summary>
        public async Task InsertarListaAsync(List<Manager> managers)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            using var tx = (MySqlTransaction)await conexion.BeginTransactionAsync();
            try { await InsertarListaAsync(managers, conexion, tx); await tx.CommitAsync(); }
            catch { await tx.RollbackAsync(); throw; }
        }

        /// <summary>
        /// Variante que se enrola en una transaccion externa, para usar dentro
        /// del flujo de carga masiva desde Excel (varios DAO compartiendo tx).
        /// ManagerID es la PK, asi que INSERT IGNORE descarta duplicados.
        /// </summary>
        public async Task InsertarListaAsync(List<Manager> managers, MySqlConnection conexion, MySqlTransaction transaccion)
        {
            foreach (var m in managers)
            {
                var sql = "INSERT IGNORE INTO Managers (ManagerID, ManagerName, ManagerEmail) VALUES (@id, @nombre, @email)";
                using var cmd = new MySqlCommand(sql, conexion, transaccion);
                cmd.Parameters.AddWithValue("@id", m.ManagerID);
                cmd.Parameters.AddWithValue("@nombre", m.ManagerName);
                cmd.Parameters.AddWithValue("@email", m.ManagerEmail);
                await cmd.ExecuteNonQueryAsync();
            }
        }
    }
}

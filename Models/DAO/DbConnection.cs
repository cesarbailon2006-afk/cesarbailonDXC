
using Microsoft.Data.SqlClient;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// Factoria minima de <see cref="SqlConnection"/> registrada como singleton
    /// en Program.cs. Encapsula la connection string (cargada de appsettings.json
    /// o Key Vault) y entrega una conexion nueva cada vez que un DAO la pide,
    /// para evitar compartir estado entre peticiones.
    /// </summary>
    public class DbConnection
    {
        private readonly string _connectionString;

        // El constructor recibe la cadena de conexión desde Program.cs
        public DbConnection(string connectionString)
        {
            _connectionString = connectionString;
        }

        /// <summary>
        /// Devuelve una conexion nueva (no abierta) lista para usar con
        /// <c>using var con = _db.GetConnection(); await con.OpenAsync();</c>.
        /// </summary>
        public SqlConnection GetConnection()
        {
            return new SqlConnection(_connectionString);
        }
    }
}
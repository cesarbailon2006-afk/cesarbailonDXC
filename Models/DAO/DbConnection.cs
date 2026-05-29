using MySqlConnector;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// Factoria minima de <see cref="MySqlConnection"/> registrada como singleton
    /// en Program.cs. Encapsula la connection string (cargada de appsettings.json)
    /// y entrega una conexion nueva cada vez que un DAO la pide, para evitar
    /// compartir estado entre peticiones.
    ///
    /// Esta rama (Practicas_DXC_primer_año) usa MySQL en local en lugar de
    /// Azure SQL. Schema cargado desde Transfer_mysql.sql.
    /// </summary>
    public class DbConnection
    {
        private readonly string _connectionString;

        public DbConnection(string connectionString)
        {
            _connectionString = connectionString;
        }

        /// <summary>
        /// Devuelve una conexion nueva (no abierta) lista para usar con
        /// <c>using var con = _db.GetConnection(); await con.OpenAsync();</c>.
        /// </summary>
        public MySqlConnection GetConnection()
        {
            return new MySqlConnection(_connectionString);
        }
    }
}
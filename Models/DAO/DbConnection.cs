
using MySqlConnector;

namespace ProyectoExcel.Models.DAO
{
    public class DbConnection
    {
        private readonly string _connectionString;

        // El constructor recibe la cadena de conexión desde Program.cs
        public DbConnection(string connectionString)
        {
            _connectionString = connectionString;
        }

        // Método que abrirá la conexión a MySQL cada vez que lo necesites
        public MySqlConnection GetConnection()
        {
            return new MySqlConnection(_connectionString);
        }
    }
}
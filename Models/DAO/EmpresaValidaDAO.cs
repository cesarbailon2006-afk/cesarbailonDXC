using Microsoft.Data.SqlClient;

namespace ProyectoExcel.Models.DAO
{
    public class EmpresaValidaDAO
    {
        private readonly DbConnection _db;

        public EmpresaValidaDAO(DbConnection db)
        {
            _db = db;
        }

        /// <summary>
        /// Obtiene todas las empresas válidas de la tabla dbo.EmpresasValidas.
        /// </summary>
        public async Task<List<string>> ObtenerTodasAsync()
        {
            var empresas = new List<string>();

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT NombreEmpresa FROM dbo.EmpresasValidas";
            using var cmd = new SqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var nombre = reader.GetString(0);
                if (!string.IsNullOrWhiteSpace(nombre))
                    empresas.Add(nombre.Trim());
            }

            return empresas;
        }

        /// <summary>
        /// Comprueba si el texto contiene al menos una empresa de la BD.
        /// Búsqueda case-insensitive por subcadena.
        /// </summary>
        public async Task<string?> ObtenerEmpresaEncontradaAsync(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;

            var empresas = await ObtenerTodasAsync();
            return empresas.FirstOrDefault(e => texto.Contains(e, StringComparison.OrdinalIgnoreCase));
        }
    }
}

using MySqlConnector;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO de la tabla CodigosDePago. Carga masiva idempotente desde Excel
    /// (cada codigo solo se inserta si no existe ya, y se rellena el
    /// IdCodigoDePago en el modelo para que el llamante pueda referenciarlo).
    /// </summary>
    public class CodigoDePagoDAO
    {
        private readonly DbConnection _db;
        public CodigoDePagoDAO(DbConnection db) { _db = db; }

        /// <summary>
        /// Inserta una lista de codigos en una transaccion propia (idempotente).
        /// </summary>
        public async Task InsertarListaAsync(List<CodigoDePago> codigos)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            using var tx = (MySqlTransaction)await conexion.BeginTransactionAsync();
            try { await InsertarListaAsync(codigos, conexion, tx); await tx.CommitAsync(); }
            catch { await tx.RollbackAsync(); throw; }
        }

        /// <summary>
        /// Variante para enlistarse en una transaccion externa (import desde Excel
        /// que abarca varios DAO). Cada codigo se inserta solo si no existe; en
        /// ambos casos se devuelve el IdCodigoDePago al modelo.
        /// </summary>
        public async Task InsertarListaAsync(List<CodigoDePago> codigos, MySqlConnection conexion, MySqlTransaction transaccion)
        {
            foreach (var cp in codigos)
            {
                // MySQL no tiene "IF NOT EXISTS ... INSERT". Patron equivalente:
                // INSERT ... SELECT ... WHERE NOT EXISTS, luego SELECT por clave natural.
                var sql = @"
                    INSERT INTO CodigosDePago (Codigo)
                    SELECT @codigo
                    WHERE NOT EXISTS (SELECT 1 FROM CodigosDePago WHERE Codigo = @codigo);
                    SELECT IdCodigoDePago FROM CodigosDePago WHERE Codigo = @codigo;";

                using var cmd = new MySqlCommand(sql, conexion, transaccion);
                cmd.Parameters.AddWithValue("@codigo", cp.Codigo);

                cp.IdCodigoDePago = System.Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
            }
        }

        /// <summary>
        /// Devuelve todos los codigos de pago ordenados alfabeticamente.
        /// </summary>
        public async Task<List<CodigoDePago>> ObtenerTodosAsync()
        {
            var lista = new List<CodigoDePago>();
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "SELECT IdCodigoDePago, Codigo FROM CodigosDePago ORDER BY Codigo";
            using var cmd = new MySqlCommand(sql, conexion);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                lista.Add(new CodigoDePago
                {
                    IdCodigoDePago = reader.GetInt32(0),
                    Codigo = reader.GetString(1)
                });
            }
            return lista;
        }
    }
}

using MySqlConnector;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO para leer los Request Subtypes validos desde la tabla SubtiposValidos en MySQL.
    /// Los datos se cachean en memoria durante 10 minutos para evitar roundtrips repetitivos.
    /// </summary>
    public class SubtipoValidoDAO
    {
        private readonly DbConnection _db;
        private readonly IMemoryCache _cache;
        private const string CacheKeyTodos = "subtipos_todos";

        public SubtipoValidoDAO(DbConnection db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        // Obtiene todos los subtipos activos para mostrarlos en listas desplegables.
        public async Task<List<SubtipoValido>> ObtenerTodosAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKeyTodos, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);

                var lista = new List<SubtipoValido>();
                var sql = "SELECT IdSubtipo, Codigo, Activo, Categoria, Turno, EsFestivo, EsFinDeSemana FROM SubtiposValidos WHERE Activo = 1 ORDER BY Codigo";

                using var conexion = _db.GetConnection();
                await conexion.OpenAsync();
                using var cmd = new MySqlCommand(sql, conexion);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    lista.Add(new SubtipoValido
                    {
                        IdSubtipo = reader.GetInt32(0),
                        Codigo = reader.GetString(1),
                        Activo = reader.GetBoolean(2),
                        Categoria = reader.IsDBNull(3) ? null : reader.GetString(3),
                        Turno = reader.IsDBNull(4) ? null : reader.GetString(4),
                        EsFestivo = reader.GetBoolean(5),
                        EsFinDeSemana = reader.GetBoolean(6)
                    });
                }

                return lista;
            }) ?? new List<SubtipoValido>();
        }

        // Inserta una lista de subtipos nuevos en la base de datos si no existen.
        // Retorna la lista actualizada con sus Ids generados por la BD.
        public async Task InsertarListaAsync(List<SubtipoValido> subtipos)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();
            using var tx = (MySqlTransaction)await conexion.BeginTransactionAsync();
            try { await InsertarListaAsync(subtipos, conexion, tx); await tx.CommitAsync(); }
            catch { await tx.RollbackAsync(); throw; }
        }

        public async Task InsertarListaAsync(List<SubtipoValido> subtipos, MySqlConnection conexion, MySqlTransaction transaccion)
        {
            foreach (var subtipo in subtipos)
            {
                // Patron MySQL: INSERT...SELECT WHERE NOT EXISTS, luego SELECT por Codigo
                // para devolver el IdSubtipo (sea generado nuevo o pre-existente).
                var sql = @"
            INSERT INTO SubtiposValidos (Codigo, Activo, EsFestivo, EsFinDeSemana)
            SELECT @codigo, 1, 0, 0
            WHERE NOT EXISTS (SELECT 1 FROM SubtiposValidos WHERE Codigo = @codigo);

            SELECT IdSubtipo FROM SubtiposValidos WHERE Codigo = @codigo;";

                using var cmd = new MySqlCommand(sql, conexion, transaccion);
                cmd.Parameters.AddWithValue("@codigo", subtipo.Codigo);

                subtipo.IdSubtipo = System.Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
            }

            // Invalidar cache tras insertar nuevos subtipos
            _cache.Remove(CacheKeyTodos);
        }

        /// <summary>
        /// Obtiene todos los codigos de subtipos activos como un HashSet para busqueda O(1).
        /// Derivado del cache de ObtenerTodosAsync para evitar queries adicionales.
        /// </summary>
        public async Task<HashSet<string>> ObtenerSubtiposActivosAsync()
        {
            var todos = await ObtenerTodosAsync();
            return new HashSet<string>(
                todos.Select(s => s.Codigo),
                StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Verifica si un subtipo especifico es valido (existe y esta activo).
        /// Derivado del cache.
        /// </summary>
        public async Task<bool> EsSubtipoValidoAsync(string codigo)
        {
            if (string.IsNullOrWhiteSpace(codigo))
                return false;

            var subtipos = await ObtenerSubtiposActivosAsync();
            return subtipos.Contains(codigo.Trim());
        }

        /// <summary>
        /// Obtiene la informacion completa de un subtipo (con categoria, turno, festivo).
        /// Derivado del cache. Retorna null si no existe.
        /// </summary>
        public async Task<SubtipoValido?> ObtenerSubtipoAsync(string codigo)
        {
            if (string.IsNullOrWhiteSpace(codigo))
                return null;

            var todos = await ObtenerTodosAsync();
            return todos.FirstOrDefault(s =>
                string.Equals(s.Codigo, codigo.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }
}

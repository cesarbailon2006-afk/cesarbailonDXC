using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace ProyectoExcel.Models.DAO
{
    /// <summary>
    /// DAO de la tabla EmpresasValidas. Mantiene el catalogo de empresas
    /// clientes contra el que se cruzan las solicitudes durante la validacion.
    /// Tambien se encarga de re-sincronizar el catalogo desde la API NLP
    /// (Python) y cachear el resultado para evitar roundtrips repetidos.
    /// </summary>
    public class EmpresaValidaDAO
    {
        private readonly DbConnection _db;
        private readonly IMemoryCache _cache;
        private readonly string _apiBaseUrl;
        private const string CacheKey = "empresas_validas";
        private const string CacheKeyIds = "empresas_validas_ids";

        public EmpresaValidaDAO(DbConnection db, IMemoryCache cache, IConfiguration configuration)
        {
            _db = db;
            _cache = cache;
            // URL del API NLP de comentarios. Misma jerarquia que en Program.cs:
            // Key Vault > appsettings.Development.json > env var > fallback productivo.
            _apiBaseUrl = configuration["ApiComentario:BaseUrl"]
                ?? "https://apicomentario-bybxabevb6gkg6am.spaincentral-01.azurewebsites.net/";
        }

        public async Task<List<string>> ObtenerTodasAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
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
            }) ?? new List<string>();
        }

        public async Task<Dictionary<string, int>> ObtenerIdsPorNombreAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKeyIds, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                var empresas = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                using var conexion = _db.GetConnection();
                await conexion.OpenAsync();

                const string sql = @"
                    SELECT IdEmpresa, NombreEmpresa
                    FROM dbo.EmpresasValidas
                    WHERE NombreEmpresa IS NOT NULL
                    ORDER BY IdEmpresa;";
                using var cmd = new SqlCommand(sql, conexion);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    var nombre = reader.GetString(1).Trim();
                    if (!string.IsNullOrWhiteSpace(nombre) && !empresas.ContainsKey(nombre))
                        empresas[nombre] = reader.GetInt32(0);
                }

                return empresas;
            }) ?? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        public async Task<int?> ObtenerIdPorNombreAsync(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre)) return null;
            var empresas = await ObtenerIdsPorNombreAsync();
            return empresas.TryGetValue(nombre.Trim(), out var idEmpresa) ? idEmpresa : null;
        }

        public async Task<bool> ExisteIdAsync(int idEmpresa)
        {
            if (idEmpresa <= 0) return false;

            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            const string sql = "SELECT 1 FROM dbo.EmpresasValidas WHERE IdEmpresa = @IdEmpresa";
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@IdEmpresa", idEmpresa);
            return await cmd.ExecuteScalarAsync() != null;
        }

        public async Task<string?> ObtenerEmpresaEncontradaAsync(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;
            var empresas = await ObtenerTodasAsync();
            return empresas.FirstOrDefault(e => texto.Contains(e, StringComparison.OrdinalIgnoreCase));
        }

        // --- CONEXIÓN MASIVA A LA IA (A PRUEBA DE BALAS) ---
        public async Task<List<string>> ObtenerEmpresasEnLoteAsync(List<string> comentarios)
        {
            if (comentarios == null || !comentarios.Any())
                return new List<string>();

            try
            {
                using var client = new HttpClient();

                // URL leida en el constructor desde configuracion (Key Vault o
                // appsettings). Concatenamos el path del endpoint del API NLP.
                var endpoint = _apiBaseUrl.TrimEnd('/') + "/detectar_empresas_lote";
                var response = await client.PostAsJsonAsync(endpoint, new { comentarios = comentarios });

                if (response.IsSuccessStatusCode)
                {
                    // 1. Leemos la respuesta como un simple texto
                    var jsonCrudo = await response.Content.ReadAsStringAsync();

                    // 2. Lo imprimimos en consola para que puedas verificar que C# lo recibe bien
                    Console.WriteLine("====== RESPUESTA RAW DESDE PYTHON ======");
                    Console.WriteLine(jsonCrudo);
                    Console.WriteLine("========================================");

                    // 3. Lo extraemos a mano (esto nunca falla por temas de mayúsculas o clases)
                    using var document = JsonDocument.Parse(jsonCrudo);
                    var raiz = document.RootElement;

                    if (raiz.TryGetProperty("empresas", out var arrayEmpresas))
                    {
                        var lista = new List<string>();
                        foreach (var elemento in arrayEmpresas.EnumerateArray())
                        {
                            var valor = elemento.GetString();
                            lista.Add(string.IsNullOrWhiteSpace(valor) ? "Sin detectar" : valor);
                        }
                        return lista;
                    }
                }
                else
                {
                    Console.WriteLine($"Error de respuesta de la IA: Código {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error de conexión con la IA (Estadísticas): {ex.Message}");
            }

            // Si todo lo anterior falla, devuelve "Sin detectar" para no romper la web
            return comentarios.Select(_ => "Sin detectar").ToList();
        }

        public async Task<bool> ExisteAsync(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre)) return false;
            var empresas = await ObtenerTodasAsync();
            return empresas.Any(e => string.Equals(e.Trim(), nombre.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        public async Task InsertarAsync(string nombre)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "INSERT INTO dbo.EmpresasValidas (NombreEmpresa) VALUES (@Nombre)";
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@Nombre", nombre.Trim());
            await cmd.ExecuteNonQueryAsync();

            _cache.Remove(CacheKey);
            _cache.Remove(CacheKeyIds);
        }

        public async Task EliminarAsync(string nombre)
        {
            using var conexion = _db.GetConnection();
            await conexion.OpenAsync();

            var sql = "DELETE FROM dbo.EmpresasValidas WHERE NombreEmpresa = @Nombre";
            using var cmd = new SqlCommand(sql, conexion);
            cmd.Parameters.AddWithValue("@Nombre", nombre.Trim());
            await cmd.ExecuteNonQueryAsync();

            _cache.Remove(CacheKey);
            _cache.Remove(CacheKeyIds);
        }
    }
}

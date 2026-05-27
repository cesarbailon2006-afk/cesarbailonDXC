// Services/AsistenteValidacionService.cs
// Cliente HTTP del microservicio Asistente IA.
//
// Sigue el mismo patron que ya teneis para ApiComentario:
//   - Lee la URL base de appsettings.json (seccion ApiAsistente)
//   - Usa IHttpClientFactory para reuso de sockets
//   - Cachea sugerencias por hash(regla, valor) — la mayoria se repiten
//
// Registrar en Program.cs:
//   builder.Services.AddHttpClient<IAsistenteValidacionService, AsistenteValidacionService>();
//   builder.Services.AddMemoryCache();

using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ProyectoExcel.Models;

namespace ProyectoExcel.Services
{
    public interface IAsistenteValidacionService
    {
        Task<SugerenciaResponse?> ObtenerSugerenciaAsync(
            SugerenciaRequest peticion,
            CancellationToken ct = default);
    }

    public class AsistenteValidacionService : IAsistenteValidacionService
    {
        private readonly HttpClient _http;
        private readonly IMemoryCache _cache;
        private readonly ILogger<AsistenteValidacionService> _logger;
        private readonly TimeSpan _ttlCache = TimeSpan.FromHours(6);

        public AsistenteValidacionService(
            HttpClient http,
            IConfiguration config,
            IMemoryCache cache,
            ILogger<AsistenteValidacionService> logger)
        {
            _http = http;
            _cache = cache;
            _logger = logger;

            var baseUrl = config["ApiAsistente:BaseUrl"]
                ?? throw new InvalidOperationException("Falta ApiAsistente:BaseUrl en appsettings.json");
            _http.BaseAddress = new Uri(baseUrl);
            _http.Timeout = TimeSpan.FromSeconds(5);
        }

        public async Task<SugerenciaResponse?> ObtenerSugerenciaAsync(
            SugerenciaRequest peticion, CancellationToken ct = default)
        {
            // Cache: misma regla + mismo valor -> misma sugerencia
            var clave = $"sug::{peticion.ReglaViolada}::{peticion.Campo}::{peticion.ValorActual}";
            if (_cache.TryGetValue<SugerenciaResponse>(clave, out var cacheada))
                return cacheada;

            try
            {
                using var resp = await _http.PostAsJsonAsync("/sugerencia", peticion, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("AsistenteIA respondio {Status}", resp.StatusCode);
                    return null;
                }

                var data = await resp.Content.ReadFromJsonAsync<SugerenciaResponse>(
                    cancellationToken: ct);
                if (data != null)
                    _cache.Set(clave, data, _ttlCache);
                return data;
            }
            catch (TaskCanceledException)
            {
                _logger.LogWarning("Timeout llamando al asistente IA");
                return null; // degrada con elegancia: el error se sigue mostrando, solo sin sugerencia
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error llamando al asistente IA");
                return null;
            }
        }
    }
}

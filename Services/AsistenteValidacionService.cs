using System.Net.Http.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using ProyectoExcel.Models;

namespace ProyectoExcel.Services;

/// <summary>
/// Cliente HTTP del microservicio Asistente IA (Python/FastAPI).
/// Sigue el mismo patron que <see cref="Validador_solicitud"/> con ApiComentario:
///   - HttpClient inyectado por <c>builder.Services.AddHttpClient&lt;...&gt;</c>
///   - BaseAddress configurada desde appsettings (ApiAsistente:BaseUrl)
///   - Timeout corto: si el servicio cae, degradamos a "sin sugerencia"
/// Anade ademas una cache por hash(regla, valor) — la mayoria de errores se
/// repiten en un mismo cargado de Excel y no merece la pena pegar N veces al
/// microservicio.
/// </summary>
public class AsistenteValidacionService
{
    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AsistenteValidacionService> _logger;
    private readonly TimeSpan _ttlCache = TimeSpan.FromHours(6);

    public AsistenteValidacionService(
        HttpClient http,
        IMemoryCache cache,
        ILogger<AsistenteValidacionService> logger)
    {
        _http = http;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// Obtiene una sugerencia para un error concreto. Devuelve null si el
    /// asistente no encuentra nada con confianza suficiente o si esta caido
    /// (el llamador degrada con elegancia y muestra el icono opaco de siempre).
    /// </summary>
    public async Task<SugerenciaResponse?> ObtenerSugerenciaAsync(
        SugerenciaRequest req,
        CancellationToken ct = default)
    {
        var clave = $"sug::{req.ReglaViolada}::{req.Campo}::{req.ValorActual}";
        if (_cache.TryGetValue<SugerenciaResponse>(clave, out var cacheada))
            return cacheada;

        try
        {
            using var resp = await _http.PostAsJsonAsync("/sugerencia", req, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("Asistente IA respondio {Status}", resp.StatusCode);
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
            _logger.LogWarning("Timeout llamando al Asistente IA");
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error llamando al Asistente IA");
            return null;
        }
    }
}

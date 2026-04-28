using Microsoft.Extensions.Primitives;

namespace ProyectoExcel.Services;

/// <summary>
/// Servicio singleton que centraliza la invalidacion masiva de cache por
/// "grupos logicos" usando <c>CancellationTokenSource</c>.
///
/// PROBLEMA QUE RESUELVE
/// El cache <c>CmtApi_{hash}</c> guarda el resultado de la API Python para
/// cada texto de comentario individual. Cuando un manager modifica una regla
/// de comentario (toggle, severidad, parametros), las entradas existentes
/// quedan obsoletas: la API ya devuelve resultados nuevos, pero el cache C#
/// sigue mostrando los viejos hasta que caduquen por TTL (10 min).
///
/// Como las claves CmtApi_{hash} son dinamicas y no enumerables, no se
/// pueden borrar una a una. La solucion estandar es asociar cada entrada
/// con un <c>CancellationChangeToken</c> compartido; al cancelar el token,
/// .NET evicta TODAS las entradas que lo tienen marcado de una sola vez,
/// en O(1).
///
/// USO
///  - Validador_solicitud al cachear:
///        entry.AddExpirationToken(_invalidator.CmtApiToken);
///  - ReglaComentarioDAO en cualquier write:
///        _invalidator.InvalidateCmtApi();
/// </summary>
public class CacheInvalidator
{
    // _cmtApiCts se reemplaza tras cada invalidacion. Las entradas viejas
    // tienen el token cancelado y caducan; las nuevas usan el CTS recien
    // creado y conviven con normalidad hasta la proxima invalidacion.
    private CancellationTokenSource _cmtApiCts = new();

    /// <summary>
    /// Token a asociar con cada entrada del cache CmtApi. Crea una instancia
    /// nueva en cada acceso para que cada entrada tenga su propio
    /// <c>CancellationChangeToken</c> sobre el mismo <c>CancellationToken</c>
    /// subyacente.
    /// </summary>
    public IChangeToken CmtApiToken => new CancellationChangeToken(_cmtApiCts.Token);

    /// <summary>
    /// Invalida de golpe todas las entradas CmtApi cacheadas. Hilo-seguro:
    /// usa <c>Interlocked.Exchange</c> para sustituir el CTS antes de cancelar
    /// el viejo, evitando carreras donde un caller obtuviera el token tras
    /// la cancelacion pero antes del swap.
    /// </summary>
    public void InvalidateCmtApi()
    {
        var oldCts = Interlocked.Exchange(ref _cmtApiCts, new CancellationTokenSource());
        oldCts.Cancel();
        oldCts.Dispose();
    }
}

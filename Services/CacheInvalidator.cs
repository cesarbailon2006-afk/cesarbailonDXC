using Microsoft.Extensions.Primitives;

namespace ProyectoExcel.Services;

/// <summary>
/// Servicio singleton que centraliza la invalidacion masiva de cache por
/// "grupos logicos" usando <c>CancellationTokenSource</c>.
///
/// PROBLEMA QUE RESUELVE
/// Al editar una regla (toggle, severidad, parametros, descripcion, crear,
/// eliminar) hay DOS familias de caches que pueden quedar obsoletas:
///
///  1. Caches de RESULTADOS de la API NLP por hash de comentario
///     (claves dinamicas <c>CmtApi_{hash}</c> y <c>CmtIA_{hash}</c>).
///     Al cambiar una regla de comentario, esos resultados cacheados
///     pueden estar evaluados contra una version vieja del set de reglas.
///
///  2. Caches de las propias LISTAS DE REGLAS que el validador consume
///     (<c>ReglasGenericas</c>, <c>ReglasCat_{categoria}</c>,
///     <c>reglas_comentario</c>, <c>reglas_validacion</c>). Si no se evictan
///     al toggear/editar, las solicitudes se siguen revalidando contra el
///     set viejo durante hasta 10 minutos (TTL).
///
/// Como las claves <c>CmtApi_{hash}</c> son dinamicas y no enumerables,
/// no se pueden borrar una a una. La solucion estandar es asociar cada
/// entrada con un <c>CancellationChangeToken</c> compartido; al cancelar
/// el token, .NET evicta TODAS las entradas que lo tienen marcado de una
/// sola vez, en O(1).
///
/// Aplicamos el mismo patron a las listas de reglas mediante un segundo
/// token (<see cref="RulesToken"/>) para garantizar que cualquier cambio
/// en una regla se refleje INMEDIATAMENTE en la siguiente validacion de
/// solicitudes, sin esperar al TTL.
///
/// USO
///  - Validador_solicitud y los DAO al cachear listas de reglas:
///        entry.AddExpirationToken(_invalidator.RulesToken);
///  - Validador_solicitud al cachear resultados NLP por solicitud:
///        entry.AddExpirationToken(_invalidator.CmtApiToken);
///  - DAO de reglas en cualquier write (toggle, severidad, parametros,
///    descripcion, crear, eliminar, reorden):
///        _invalidator.InvalidateAll();
/// </summary>
public class CacheInvalidator
{
    // Cada *Cts se reemplaza tras cada invalidacion. Las entradas viejas
    // tienen el token cancelado y caducan; las nuevas usan el CTS recien
    // creado y conviven con normalidad hasta la proxima invalidacion.
    private CancellationTokenSource _cmtApiCts = new();
    private CancellationTokenSource _rulesCts = new();

    /// <summary>
    /// Token a asociar con cada entrada del cache de RESULTADOS NLP por
    /// comentario (<c>CmtApi_{hash}</c>, <c>CmtIA_{hash}</c>). Crea una
    /// instancia nueva en cada acceso para que cada entrada tenga su
    /// propio <c>CancellationChangeToken</c> sobre el mismo
    /// <c>CancellationToken</c> subyacente.
    /// </summary>
    public IChangeToken CmtApiToken => new CancellationChangeToken(_cmtApiCts.Token);

    /// <summary>
    /// Token a asociar con cada entrada del cache de LISTAS DE REGLAS
    /// que el validador consume (<c>ReglasGenericas</c>,
    /// <c>ReglasCat_{categoria}</c>, <c>reglas_comentario</c>,
    /// <c>reglas_validacion</c>). Se cancela cuando se modifica cualquier
    /// regla, garantizando que la siguiente <c>ValidarAsync(s)</c> traiga
    /// el set actualizado.
    /// </summary>
    public IChangeToken RulesToken => new CancellationChangeToken(_rulesCts.Token);

    /// <summary>
    /// Invalida de golpe todas las entradas <c>CmtApi_*</c>/<c>CmtIA_*</c>
    /// cacheadas. Hilo-seguro: usa <c>Interlocked.Exchange</c> para sustituir
    /// el CTS antes de cancelar el viejo, evitando carreras donde un caller
    /// obtuviera el token tras la cancelacion pero antes del swap.
    /// </summary>
    public void InvalidateCmtApi()
    {
        var oldCts = Interlocked.Exchange(ref _cmtApiCts, new CancellationTokenSource());
        oldCts.Cancel();
        oldCts.Dispose();
    }

    /// <summary>
    /// Invalida todos los caches de listas de reglas (general / categoria /
    /// comentario). Llamar tras cualquier write en los DAO de reglas para
    /// que la siguiente validacion de solicitudes use el set actualizado.
    /// </summary>
    public void InvalidateRules()
    {
        var oldCts = Interlocked.Exchange(ref _rulesCts, new CancellationTokenSource());
        oldCts.Cancel();
        oldCts.Dispose();
    }

    /// <summary>
    /// Invalida ambas familias de caches de una sola llamada. Es lo que
    /// debe llamar cualquier write en los DAO de reglas: garantiza que (a)
    /// la siguiente lectura de reglas trae el set actualizado y (b) los
    /// resultados NLP cacheados se descartan para revalidarse contra las
    /// reglas nuevas.
    /// </summary>
    public void InvalidateAll()
    {
        InvalidateRules();
        InvalidateCmtApi();
    }
}

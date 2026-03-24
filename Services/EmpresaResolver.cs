using System.Text.RegularExpressions;

namespace ProyectoExcel.Services;

public class EmpresaResolver
{
    // Mapeo de código de empresa → nombre completo
    private static readonly Dictionary<string, string> EmpresaMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "MAP", "MAPFRE" },
        { "MP",  "MAPFRE" },
        { "BM",  "Bancamarch" },
        { "GST", "GESTAMP" },
        { "SE",  "Seur" },
        { "SL",  "Santalucía" },
        { "TO",  "TOUS" },
        // Códigos pendientes de identificar:
        // { "BB",  "???" },
        // { "AC",  "???" },
        // { "CU",  "???" },
        // { "MN",  "???" },
    };

    // Patrón: ES{dígito}-{dígito(s)}{LETRAS empresa}{números y puntos...}
    private static readonly Regex CodigoEmpresaRegex = new(
        @"ES\d-\d+?([A-Z]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Extrae el código de empresa (letras) del campo CommentsNotes.
    /// Ejemplo: "Solicitud: ES1-8BB31.01.02 - ..." → "BB"
    /// </summary>
    public static string? ExtraerCodigoEmpresa(string? commentsNotes)
    {
        if (string.IsNullOrWhiteSpace(commentsNotes))
            return null;

        var match = CodigoEmpresaRegex.Match(commentsNotes);
        return match.Success ? match.Groups[1].Value.ToUpper() : null;
    }

    /// <summary>
    /// Obtiene el nombre de la empresa a partir del campo CommentsNotes.
    /// Retorna null si no se pudo extraer o no está mapeado.
    /// </summary>
    public static string? ObtenerNombreEmpresa(string? commentsNotes)
    {
        var codigo = ExtraerCodigoEmpresa(commentsNotes);
        if (codigo == null) return null;

        return EmpresaMap.TryGetValue(codigo, out var nombre) ? nombre : null;
    }

    /// <summary>
    /// Obtiene el nombre de la empresa, o "Empresa desconocida ({código})" si no está mapeada.
    /// Retorna null si no se encontró ningún código en el comentario.
    /// </summary>
    public static string? ObtenerNombreEmpresaODefault(string? commentsNotes)
    {
        var codigo = ExtraerCodigoEmpresa(commentsNotes);
        if (codigo == null) return null;

        return EmpresaMap.TryGetValue(codigo, out var nombre)
            ? nombre
            : $"Empresa desconocida ({codigo})";
    }
}

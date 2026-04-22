namespace ProyectoExcel.Models;

/// <summary>
/// Fila de la tabla PrefijosEmpresa. La clave natural es (Prefijo, Pais):
/// el mismo prefijo puede resolver a empresas distintas segun pais.
/// </summary>
public class PrefijoEmpresa
{
    public int IdPrefijo { get; set; }
    public string Prefijo { get; set; } = string.Empty;
    public string Pais { get; set; } = "ES";
    public string Empresa { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;
    public DateTime FechaAlta { get; set; }
}

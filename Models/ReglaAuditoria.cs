namespace ProyectoExcel.Models;

/// <summary>
/// Registro de un evento de auditoria sobre cualquier tabla de reglas.
/// </summary>
public class ReglaAuditoria
{
    public int IdAuditoria { get; set; }
    public string TablaRegla { get; set; } = string.Empty;  // GENERAL | CATEGORIA | COMENTARIO
    public int? IdReglaOrigen { get; set; }
    public string? Codigo { get; set; }
    public string Accion { get; set; } = string.Empty;
    public int? ManagerID { get; set; }
    public string? ManagerName { get; set; }
    public string? ValoresAntes { get; set; }
    public string? ValoresDespues { get; set; }
    public DateTime FechaAccion { get; set; }
}

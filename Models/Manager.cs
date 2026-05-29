namespace ProyectoExcel.Models;

/// <summary>
/// Manager: usuario corporativo (autenticado con Azure AD) que gestiona y
/// valida solicitudes de empleados a su cargo. La identidad del manager
/// se popula en la sesion durante el flujo OIDC (ver Program.cs:OnTokenValidated).
/// </summary>
public class Manager
{
    public int ManagerID { get; set; }
    public string? ManagerName { get; set; }
    public string? ManagerEmail { get; set; }

    // Un manager gestiona muchas solicitudes
    public ICollection<Solicitud> Solicitudes { get; set; }
}
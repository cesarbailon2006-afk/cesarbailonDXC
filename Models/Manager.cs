namespace ProyectoExcel.Models;

public class Manager
{
    public int ManagerID { get; set; }
    public string? ManagerName { get; set; }
    public string? ManagerEmail { get; set; }

    // Un manager gestiona muchas solicitudes
    public ICollection<Solicitud> Solicitudes { get; set; }
}
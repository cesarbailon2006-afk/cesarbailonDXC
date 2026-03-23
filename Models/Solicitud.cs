namespace ProyectoExcel.Models;

public class Solicitud
{
    public int IdSolicitud { get; set; }
    public int IdEmpleado { get; set; }
    public int ManagerID { get; set; }

    public string? RequestType { get; set; }
    public string? RequestSubtype { get; set; }
    public DateTime? DateCreated { get; set; }
    public DateTime? DateFirstSubmitted { get; set; }
    public int DaysSinceFirstSubmission { get; set; }
    public string? CurrentRequestStatus { get; set; }
    public DateTime? CurrentRequestStatusDate { get; set; }
    public string? CurrentRequestStatusDesc { get; set; }
    public bool Validada { get; set; }

    // Relaciones
    public Empleado Empleado { get; set; }
    public Manager Manager { get; set; }

    // Una solicitud tiene un detalle (1-1)
    public DetalleSolicitud detalles { get; set; }
}
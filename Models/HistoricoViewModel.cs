namespace ProyectoExcel.Models;

/// <summary>
/// Fila plana del historico de solicitudes: aplana en un unico DTO los datos
/// del empleado, manager, solicitud y primer detalle. Pensado para listar
/// solicitudes ya validadas / cerradas sin tener que navegar las relaciones.
/// </summary>
public class HistoricoViewModel
{
    // Empleado
    public int IdEmpleado { get; set; }
    public string NombreEmpleado { get; set; }
    public string EmployeeEmail { get; set; }
    public string CurrentEmployeePayrule { get; set; }

    // Manager
    public int ManagerID { get; set; }
    public string ManagerName { get; set; }
    public string ManagerEmail { get; set; }

    // Solicitud
    public int IdSolicitud { get; set; }
    public string RequestSubtype { get; set; }
    public bool Validada { get; set; }

    // Opcional
    public DateTime? DateCreated { get; set; }          
    public DateTime DateFirstSubmitted { get; set; }
    public string CurrentRequestStatus { get; set; }
    public DateTime CurrentRequestStatusDate { get; set; }

    // Detalle
    public DateTime FechaInicio { get; set; }
    public DateTime FechaFin { get; set; }
    public string CodigoDePago { get; set; }

    // Opcional
    public decimal? AmountInHours { get; set; }        
    public string CommentsNotes { get; set; }
}

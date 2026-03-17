namespace ProyectoExcel.Models;

public class Empleado
{
    public int IdEmpleado { get; set; }
    public string? NombreEmpleado { get; set; }
    public string? EmployeeEmail { get; set; }
    public string? CurrentEmployeePayrule { get; set; }
    public string? CurrentEmployeeAccrualProfile { get; set; }

    // Un empleado tiene muchas solicitudes
    public ICollection<Solicitud> Solicitudes { get; set; }
}
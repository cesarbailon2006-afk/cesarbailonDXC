namespace ProyectoExcel.Models;

/// <summary>
/// Empleado al que se le imputan solicitudes. NO es un usuario autenticado de
/// la app (esos son los Managers); aqui solo guardamos los datos minimos para
/// asociar la solicitud a una persona (id, email, payrule, accrual profile).
/// </summary>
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
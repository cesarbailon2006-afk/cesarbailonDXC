namespace ProyectoExcel.Models;

public class SolicitudesPendientesViewModel
{
    public List<SolicitudConErrores> SolicitudesValidas { get; set; } = new();
    public List<SolicitudConErrores> SolicitudesConErrores { get; set; } = new();
    public List<Manager> Managers { get; set; } = new();
}

public class SolicitudConErrores
{
    public Solicitud Solicitud { get; set; }
    public List<ValidationError> Errores { get; set; } = new();
}

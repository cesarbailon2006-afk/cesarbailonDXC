namespace ProyectoExcel.Models;

/// <summary>
/// ViewModel de la pantalla "Solicitudes pendientes". Separa las solicitudes
/// en dos cubos (validas vs con errores) para que la UI pueda mostrarlas
/// en pestanas distintas. Tambien lleva la lista de managers para el filtro.
/// </summary>
public class SolicitudesPendientesViewModel
{
    public List<SolicitudConErrores> SolicitudesValidas { get; set; } = new();
    public List<SolicitudConErrores> SolicitudesConErrores { get; set; } = new();
    public List<Manager> Managers { get; set; } = new();
}

/// <summary>
/// Solicitud + lista de errores que produjo el <see cref="Services.Validador_solicitud"/>
/// al evaluarla contra las reglas activas. Si <c>Errores</c> esta vacia, la
/// solicitud se considera valida.
/// </summary>
public class SolicitudConErrores
{
    public Solicitud Solicitud { get; set; }
    public List<ValidationError> Errores { get; set; } = new();
}

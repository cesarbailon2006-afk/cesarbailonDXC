namespace ProyectoExcel.Models;

/// <summary>
/// Resultado de una regla de validacion fallida sobre una solicitud o detalle.
/// Lo emite <see cref="Services.Validador_solicitud"/> y lo consume la UI de
/// "Solicitudes pendientes" para mostrar al manager que esta mal y por que.
/// </summary>
public class ValidationError
{
    public string Codigo { get; set; }
    public string Campo { get; set; }
    public string Tabla { get; set; }
    public string Severidad { get; set; } 
    public string Descripcion { get; set; }
}

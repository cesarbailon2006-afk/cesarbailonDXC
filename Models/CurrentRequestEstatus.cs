namespace ProyectoExcel.Models
{
    /// <summary>
    /// Estado actual de una solicitud (pendiente, aprobada, rechazada, etc.).
    /// Catalogo en la tabla CurrentRequestStatus.
    /// </summary>
    public class CurrentRequestStatus
    {
        public int IdCurrentRequestStatus { get; set; }
        public string Nombre { get; set; }
    }
}
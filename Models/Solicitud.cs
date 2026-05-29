using System;

namespace ProyectoExcel.Models
{
    /// <summary>
    /// Solicitud de un empleado (cabecera). Agrupa metadatos generales
    /// (tipo, subtipo, fechas, estado) y se enlaza con uno o varios
    /// <see cref="DetalleSolicitud"/> que contienen las lineas concretas.
    /// El flag <c>Validada</c> indica si un manager ya la reviso.
    /// </summary>
    public class Solicitud
    {
        public int IdSolicitud { get; set; }
        public int IdEmpleado { get; set; }
        public int ManagerID { get; set; }

        public string? RequestType { get; set; }
        
        public int IdSubtipo { get; set; }
        
        
        public DateTime? DateCreated { get; set; }
        public DateTime? DateFirstSubmitted { get; set; }
        public int DaysSinceFirstSubmission { get; set; }

        
        public int? IdCurrentRequestStatus { get; set; }
       
        

        public DateTime? CurrentRequestStatusDate { get; set; }
        public string? CurrentRequestStatusDesc { get; set; }
        public bool Validada { get; set; }

        public Empleado Empleado { get; set; }
        public Manager Manager { get; set; }
        public DetalleSolicitud detalles { get; set; }
        public CurrentRequestStatus CurrentRequestStatusObj { get; set; }
        public SubtipoValido? SubtipoObj { get; set; }
    }
}
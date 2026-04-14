using System;

namespace ProyectoExcel.Models
{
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

        // Si esta solicitud fue dividida por cruce DIA/NOCHE, apunta al IdSolicitud
        // de la otra mitad (la "hermana"). Es bidireccional: ambas se enlazan entre si.
        public int? IdSolicitudHermana { get; set; }

        public Empleado Empleado { get; set; }
        public Manager Manager { get; set; }
        public DetalleSolicitud detalles { get; set; }
        public CurrentRequestStatus CurrentRequestStatusObj { get; set; }
        public SubtipoValido? SubtipoObj { get; set; }
    }
}
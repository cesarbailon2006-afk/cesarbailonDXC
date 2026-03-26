using System;

namespace ProyectoExcel.Models
{
    public class DetalleSolicitud
    {
        public int IdDetalle { get; set; }
        public int IdSolicitud { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public TimeSpan HoraInicio { get; set; }

       
        public int? IdCodigoDePago { get; set; }
        
        

        public decimal AmountInHours { get; set; }
        public string? SymbolicSourceType { get; set; }
        public string? SymbolicAmountType { get; set; }
        public decimal UnavailableAmountHours { get; set; }
        public bool OverrideShift { get; set; }
        public bool CreateOpenShift { get; set; }
        public bool AutomaticApproval { get; set; }
        public string? CommentsNotes { get; set; }

        public CodigoDePago CodigoDePagoObj { get; set; }
    }
}
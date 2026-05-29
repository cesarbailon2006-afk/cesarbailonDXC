using System;

namespace ProyectoExcel.Models
{
    /// <summary>
    /// Linea de detalle de una solicitud: fecha, codigo de pago, horas, flags
    /// (Override/CreateOpenShift/AutomaticApproval) y comentarios libres.
    /// Una solicitud puede tener varios detalles (relacion 1:N con Solicitudes).
    /// </summary>
    public class DetalleSolicitud
    {
        public int IdDetalle { get; set; }
        public int IdSolicitud { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public TimeSpan? HoraInicio { get; set; }


        public int? IdCodigoDePago { get; set; }
        
        

        public decimal? AmountInHours { get; set; }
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
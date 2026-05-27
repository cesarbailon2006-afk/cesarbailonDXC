// Models/ErrorConSugerenciaViewModel.cs
//
// ViewModel que envuelve cada error con la sugerencia que devuelve el
// Asistente IA. La vista Razor pinta una tarjeta usando este objeto.
//
// Crea este fichero en Project_DXC/Models/.

using System.Collections.Generic;

namespace ProyectoExcel.Models
{
    /// <summary>
    /// Un error de validacion enriquecido con la sugerencia que produjo la IA.
    /// </summary>
    public class ErrorConSugerencia
    {
        // Datos del error que ya produce Validador_solicitud
        public int IdSolicitud { get; set; }
        public int? IdDetalle { get; set; }
        public string Campo { get; set; } = string.Empty;
        public string ValorActual { get; set; } = string.Empty;
        public string CodigoRegla { get; set; } = string.Empty;
        public string Severidad { get; set; } = "ERROR";   // ERROR | WARNING
        public string MensajeOriginal { get; set; } = string.Empty;

        // Sugerencia que devuelve la IA. Puede ser null si:
        //  - el asistente esta caido,
        //  - timeouted,
        //  - la confianza no llego a los umbrales.
        // En esos casos la UI cae al icono opaco de hoy (degradacion segura).
        public SugerenciaResponse? Sugerencia { get; set; }

        // Util para el front:
        public bool TieneSugerenciaAplicable =>
            Sugerencia?.Sugerencia is not null
            && Sugerencia.Sugerencia.Confianza >= 0.8;
    }

    /// <summary>
    /// ViewModel agregado para la pantalla de Solicitudes Pendientes.
    /// </summary>
    public class SolicitudesPendientesViewModel
    {
        public List<Solicitud> SolicitudesValidas { get; set; } = new();
        public List<SolicitudErronea> SolicitudesConErrores { get; set; } = new();
    }

    /// <summary>
    /// Una solicitud erronea con la lista de errores ya enriquecidos por la IA.
    /// (Reemplaza el shape "simple" actual sin romper la tabla — los campos
    /// originales siguen estando.)
    /// </summary>
    public class SolicitudErronea
    {
        public int IdSolicitud { get; set; }
        public string NombreEmpleado { get; set; } = string.Empty;
        public string NombreManager { get; set; } = string.Empty;
        public string Subtipo { get; set; } = string.Empty;
        public List<ErrorConSugerencia> Errores { get; set; } = new();
    }
}

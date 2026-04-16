using System;
using System.Collections.Generic;

namespace ProyectoExcel.Models
{
    public class EstadisticasViewModel
    {
        public Empleado Empleado { get; set; }
        public DateTime FechaDesde { get; set; }
        public DateTime FechaHasta { get; set; }

        // Evolución mensual
        public Dictionary<string, int> GuardiasPorMes { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, int> IntervencionesPorMes { get; set; } = new Dictionary<string, int>();

        // Rosco de empresas (Solo para intervenciones)
        public Dictionary<string, int> IntervencionesPorEmpresa { get; set; } = new Dictionary<string, int>();
    }
}
using System;
using System.Collections.Generic;

namespace ProyectoExcel.Models
{
    public class EstadisticasEmpresaViewModel
    {
        public string NombreEmpresa { get; set; } = string.Empty;
        public DateTime FechaDesde { get; set; }
        public DateTime FechaHasta { get; set; }

        // KPIs
        public int TotalGuardias { get; set; }
        public int TotalIntervenciones { get; set; }
        public decimal TotalHoras { get; set; }
        public int TotalTrabajadores { get; set; }
        public decimal MediaIntervencionesPorGuardia { get; set; }

        // Evolución mensual
        public Dictionary<string, int> GuardiasPorMes { get; set; } = new();
        public Dictionary<string, int> IntervencionesPorMes { get; set; } = new();

        // Desglose por trabajador
        public List<TrabajadorEmpresaInfo> Trabajadores { get; set; } = new();
    }

    public class TrabajadorEmpresaInfo
    {
        public int IdEmpleado { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public int Guardias { get; set; }
        public int Intervenciones { get; set; }
        public decimal Horas { get; set; }
    }
}

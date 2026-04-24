using System;
using System.Collections.Generic;

namespace ProyectoExcel.Models
{
    public class EstadisticasViewModel
    {
        public Empleado Empleado { get; set; }
        public DateTime FechaDesde { get; set; }
        public DateTime FechaHasta { get; set; }

        // KPIs principales
        public int TotalGuardias { get; set; }
        public int TotalIntervenciones { get; set; }
        public decimal TotalHoras { get; set; }
        public int TotalEmpresas { get; set; }
        public decimal MediaIntervencionesPorGuardia { get; set; }

        // Evolución mensual (Gráficas de Barras)
        public Dictionary<string, int> GuardiasPorMes { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, int> IntervencionesPorMes { get; set; } = new Dictionary<string, int>();

        // Distribución por Empresas
        public Dictionary<string, int> IntervencionesPorEmpresa { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, int> GuardiasPorEmpresa { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, decimal> HorasPorEmpresa { get; set; } = new Dictionary<string, decimal>();

        // Relación intervenciones por guardia (clave = fecha guardia, valor = nº intervenciones ese día)
        public Dictionary<string, int> IntervencionesPorGuardia { get; set; } = new Dictionary<string, int>();
    }
}
using System;
using System.Collections.Generic;

namespace ProyectoExcel.Models
{
    public class EstadisticasViewModel
    {
        public Empleado Empleado { get; set; }
        public DateTime FechaDesde { get; set; }
        public DateTime FechaHasta { get; set; }

        // Evolución mensual (Gráficas de Barras)
        public Dictionary<string, int> GuardiasPorMes { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, int> IntervencionesPorMes { get; set; } = new Dictionary<string, int>();

        // Distribución por Empresas detectadas por la IA (Roscos)
        public Dictionary<string, int> IntervencionesPorEmpresa { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, int> GuardiasPorEmpresa { get; set; } = new Dictionary<string, int>();
    }
}
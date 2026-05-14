using System;
using System.Collections.Generic;

namespace ProyectoExcel.Models
{
    public class EstadisticasIndexViewModel
    {
        public List<Empleado> Empleados { get; set; } = new();
        public List<EmpleadoVacacionesViewModel> EmpleadosVacaciones { get; set; } = new();
        public List<Manager> Managers { get; set; } = new();
        public Dictionary<int, List<string>> ManagersPorEmpleado { get; set; } = new();
    }

    public class EmpleadoVacacionesViewModel
    {
        public Empleado Empleado { get; set; } = new();
        public List<string> Managers { get; set; } = new();
        public List<Solicitud> Solicitudes { get; set; } = new();
    }

    public class VacacionesEmpleadoViewModel
    {
        public Empleado Empleado { get; set; } = new();
        public DateTime? FechaDesde { get; set; }
        public DateTime? FechaHasta { get; set; }
        public List<string> Managers { get; set; } = new();
        public List<Solicitud> Solicitudes { get; set; } = new();

        public int TotalSolicitudes => Solicitudes.Count;
        public DateTime? PrimeraFechaInicio => Solicitudes
            .Where(s => s.detalles?.FechaInicio != null)
            .Select(s => s.detalles!.FechaInicio)
            .Min();
        public DateTime? UltimaFechaInicio => Solicitudes
            .Where(s => s.detalles?.FechaInicio != null)
            .Select(s => s.detalles!.FechaInicio)
            .Max();
        public string ManagerResumen => Managers.Any() ? string.Join(", ", Managers) : "-";
    }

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

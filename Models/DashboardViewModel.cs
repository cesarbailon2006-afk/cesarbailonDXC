namespace ProyectoExcel.Models;

/// <summary>
/// Datos agregados para el Dashboard (pagina de inicio).
/// </summary>
public class DashboardViewModel
{
    public int TotalSolicitudes { get; set; }
    public int SolicitudesValidadas { get; set; }
    public int SolicitudesPendientes { get; set; }
    public int TotalEmpleados { get; set; }
    public int TotalManagers { get; set; }

    public int ReglasActivas { get; set; }
    public int ReglasTotales { get; set; }
    public int AuditoriaUltimas24h { get; set; }

    /// <summary>Porcentaje de solicitudes validadas sobre el total (0-100).</summary>
    public int PorcentajeValidacion =>
        TotalSolicitudes == 0 ? 0 : (int)Math.Round(100.0 * SolicitudesValidadas / TotalSolicitudes);

    /// <summary>Porcentaje de reglas activas sobre el total (0-100).</summary>
    public int PorcentajeReglasActivas =>
        ReglasTotales == 0 ? 0 : (int)Math.Round(100.0 * ReglasActivas / ReglasTotales);

    /// <summary>Manager actual (para el saludo).</summary>
    public string ManagerName { get; set; } = "Manager";

    /// <summary>Ultimos eventos de auditoria para mostrar en el feed.</summary>
    public List<ReglaAuditoria> ActividadReciente { get; set; } = new();
}

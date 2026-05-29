using System;

namespace ProyectoExcel.Models;

/// <summary>
/// Una fila de la tabla solicitudesauditoria, tal y como la consume la
/// pantalla "Registro de Solicitudes". Es un mapeo 1:1 con las columnas
/// + algunos campos derivados utiles para la vista.
/// </summary>
public class RegistroAuditoria
{
    public int IdAuditoria { get; set; }
    public string TablaOrigen { get; set; } = string.Empty;
    public int IdSolicitud { get; set; }
    public int? IdDetalle { get; set; }
    public string Accion { get; set; } = string.Empty;
    public string? CampoModificado { get; set; }
    public string? ValoresAntes { get; set; }
    public string? ValoresDespues { get; set; }
    public int ManagerID { get; set; }
    public string ManagerName { get; set; } = string.Empty;
    public DateTime FechaAccion { get; set; }
    public string? RazonCambio { get; set; }

    /// <summary>
    /// Texto amigable para la columna "Accion" en la vista.
    /// Convierte VALIDAR -> "Validada", DESCARGAR_ERRONEAS_IA -> "Descarga con IA", etc.
    /// </summary>
    public string AccionAmigable => Accion switch
    {
        "VALIDAR" => "Validada",
        "DESCARGAR_ERRONEAS" => "Descarga (Kronos)",
        "DESCARGAR_ERRONEAS_IA" => "Descarga (con IA)",
        "DESCARGAR_VALIDAS" => "Descarga (validas)",
        "CARGAR_EXCEL" => "Carga Excel",
        "APLICAR_SUGERENCIA" => "Sugerencia IA aplicada",
        "EDITAR" => "Editada",
        _ => Accion
    };

    /// <summary>
    /// Color (clase Bootstrap) que pinta el badge segun la accion.
    /// </summary>
    public string CssBadge => Accion switch
    {
        "VALIDAR" => "bg-success",
        "DESCARGAR_ERRONEAS" => "bg-secondary",
        "DESCARGAR_ERRONEAS_IA" => "bg-danger",
        "DESCARGAR_VALIDAS" => "bg-success",
        "CARGAR_EXCEL" => "bg-info text-dark",
        "APLICAR_SUGERENCIA" => "bg-primary",
        "EDITAR" => "bg-warning text-dark",
        _ => "bg-light text-dark"
    };
}

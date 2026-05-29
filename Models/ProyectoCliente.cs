using System;

namespace ProyectoExcel.Models
{
    /// <summary>
    /// Fila de la tabla ProyectosCliente. Cada fila es un codigo WBS COMPLETO
    /// (p.ej. "ES1-8MAP6.01.04") ligado a un prefijo de PrefijosEmpresa.
    ///
    /// Activo es solo informativo de momento (no hay evaluador CMT-009 activo).
    /// Sirve para que el admin marque proyectos "desactualizados" desde la UI
    /// y que el dia que se active el cross-check ya este la data preparada.
    /// </summary>
    public class ProyectoCliente
    {
        public int IdProyecto { get; set; }
        public string CodigoCompleto { get; set; } = string.Empty;
        public int? IdPrefijo { get; set; }
        public int? IdEmpresa { get; set; }
        public string? NombreEmpresa { get; set; }
        public string? NombreProyecto { get; set; }
        public bool Activo { get; set; } = true;
        public DateTime FechaAlta { get; set; }
    }
}

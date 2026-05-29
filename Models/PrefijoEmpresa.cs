using System;

namespace ProyectoExcel.Models
{
    /// <summary>
    /// Fila de la tabla PrefijosEmpresa. Asocia un prefijo alfa de codigo WBS
    /// (p.ej. "MAP", "BB", "GST") + pais ("ES" / "PT") a una empresa cliente.
    ///
    /// En el modelo flat actual, "Empresa" es una cadena suelta (no FK). Dos
    /// prefijos pueden apuntar a la misma empresa, por ejemplo "MAP" y "MP"
    /// ambos -> "Mapfre", lo que en la vista arbol se renderiza como dos
    /// ramas distintas bajo el mismo nodo "Mapfre".
    /// </summary>
    public class PrefijoEmpresa
    {
        public int IdPrefijo { get; set; }
        public string Prefijo { get; set; } = string.Empty;
        public string Pais { get; set; } = "ES";
        public string Empresa { get; set; } = string.Empty;
        public bool Activo { get; set; } = true;
        public DateTime FechaAlta { get; set; }
    }
}

namespace ProyectoExcel.Models;

public class ValidationError
{
    public string Codigo { get; set; }
    public string Campo { get; set; }
    public string Tabla { get; set; }
    public string Severidad { get; set; } // "ERROR" o "WARNING"
    public string Descripcion { get; set; }
}

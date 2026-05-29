namespace ProyectoExcel.Models
{
    /// <summary>
    /// Codigo de pago aplicable a un detalle de solicitud (vacaciones, baja,
    /// formacion, etc.). Catalogo gestionado en la tabla CodigosDePago.
    /// </summary>
    public class CodigoDePago
    {
        public int IdCodigoDePago { get; set; }
        public string Codigo { get; set; }
    }
}
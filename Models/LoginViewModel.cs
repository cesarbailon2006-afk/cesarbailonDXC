using System.ComponentModel.DataAnnotations;

namespace ProyectoExcel.Models
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Debe seleccionar un manager.")]
        [Display(Name = "Manager")]
        public int ManagerID { get; set; }

        [Required(ErrorMessage = "Debe introducir la contraseña.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña")]
        public string Password { get; set; } = string.Empty;

        public List<Manager> Managers { get; set; } = new();
    }
}

using System.ComponentModel.DataAnnotations;

namespace HoneyBack.DTOs.Auth
{
    public class EliminarCuentaDto
    {
        [MaxLength(100, ErrorMessage = "La contraseña no puede exceder 100 caracteres")]
        public string? Password { get; set; }
    }
}

using HoneyBack.DTOs;

namespace HoneyBack.Servicios
{
    public interface IUsuariosService
    {
        Task<UsuarioResponseDto?> ObtenerPorIdAsync(int id);

        /// <summary>Devuelve Ajeno si el email es de otro usuario.</summary>
        Task<Resultado<UsuarioResponseDto>> ObtenerPorEmailAsync(int usuarioId, string email);

        /// <summary>Devuelve Conflicto si el email nuevo ya lo usa otro usuario.</summary>
        Task<Resultado<UsuarioResponseDto>> ActualizarAsync(int id, UsuarioUpdateDto dto);

        Task<bool> EliminarCuentaAsync(int id);
    }
}

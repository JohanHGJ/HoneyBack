using HoneyBack.DTOs;

namespace HoneyBack.Servicios
{
    public interface IConfiguracionesUsuarioService
    {
        Task<ConfiguracionUsuarioResponseDto?> ObtenerPorUsuarioIdAsync(int usuarioId);
        Task<Resultado<ConfiguracionUsuarioResponseDto>> ObtenerPorIdAsync(int usuarioId, int id);

        /// <summary>Devuelve Conflicto si el usuario ya tiene configuración.</summary>
        Task<Resultado<ConfiguracionUsuarioResponseDto>> CrearAsync(int usuarioId, ConfiguracionUsuarioCreateDto dto);

        Task<Resultado<ConfiguracionUsuarioResponseDto>> ActualizarAsync(int usuarioId, int id, ConfiguracionUsuarioUpdateDto dto);
        Task<EstadoRecurso> EliminarAsync(int usuarioId, int id);
        Task<bool> MarcarComoVeterano(int usuarioId);
    }
}

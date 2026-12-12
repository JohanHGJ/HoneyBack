using HoneyBack.DTOs;

namespace HoneyBack.Servicios
{
    /// <summary>Un módulo desconocido o el límite de registros superado se informan con ReglaNegocioException.</summary>
    public interface IEntornosPersonalesService
    {
        Task<List<EntornoPersonalResponseDto>> ObtenerPorUsuarioAsync(int usuarioId);
        Task<List<EntornoPersonalResponseDto>> ObtenerPorUsuarioYModuloAsync(int usuarioId, string moduloClave);
        Task<Resultado<EntornoPersonalResponseDto>> ObtenerPorIdAsync(int usuarioId, int id);
        Task<EntornoPersonalResponseDto> CrearAsync(int usuarioId, EntornoPersonalCreateDto dto);
        Task<Resultado<EntornoPersonalResponseDto>> ActualizarAsync(int usuarioId, int id, EntornoPersonalUpdateDto dto);
        Task<EstadoRecurso> EliminarAsync(int usuarioId, int id);
        Task<int> EliminarTodosPorModuloAsync(int usuarioId, string moduloClave);
    }
}

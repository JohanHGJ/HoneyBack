using HoneyBack.DTOs;

namespace HoneyBack.Servicios
{
    public interface ISesionesService
    {
        Task<List<SesionResponseDto>> ObtenerPorUsuarioAsync(int usuarioId);
        Task<Resultado<SesionResponseDto>> ObtenerPorIdAsync(int usuarioId, long id);
        Task<SesionResponseDto> CrearAsync(int usuarioId, SesionCreateDto dto, string? ip, string? userAgent);
        Task<EstadoRecurso> EliminarAsync(int usuarioId, long id);
        Task<bool> ValidarTokenAsync(string token);
        Task LimpiarSesionesExpiradasAsync();
    }
}

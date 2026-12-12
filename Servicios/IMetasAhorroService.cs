using HoneyBack.DTOs;

namespace HoneyBack.Servicios
{
    public interface IMetasAhorroService
    {
        Task<List<MetaAhorroResponseDto>> ObtenerPorUsuarioAsync(int usuarioId);
        Task<PaginaDto<MetaAhorroResponseDto>> ObtenerPaginaAsync(int usuarioId, int pagina, int? tamano);
        Task<Resultado<MetaAhorroResponseDto>> ObtenerPorIdAsync(int usuarioId, int id);
        Task<List<MetaAhorroResponseDto>> ObtenerActivasPorUsuarioAsync(int usuarioId);
        Task<List<MetaAhorroResponseDto>> ObtenerCompletadasPorUsuarioAsync(int usuarioId);
        Task<MetaAhorroResponseDto> CrearAsync(int usuarioId, MetaAhorroCreateDto dto);
        Task<Resultado<MetaAhorroResponseDto>> ActualizarAsync(int usuarioId, int id, MetaAhorroUpdateDto dto);
        Task<Resultado<MetaAhorroResponseDto>> ActualizarMontoAsync(int usuarioId, int id, decimal nuevoMonto);
        Task<EstadoRecurso> MarcarComoCompletadaAsync(int usuarioId, int id);
        Task<EstadoRecurso> EliminarAsync(int usuarioId, int id);
    }
}

using HoneyBack.DTOs;
using HoneyBack.Models;

namespace HoneyBack.Servicios
{
    public interface ITransaccionesService
    {
        Task<List<TransaccionResponseDto>> ObtenerPorUsuarioAsync(int usuarioId);
        Task<PaginaDto<TransaccionResponseDto>> ObtenerPaginaAsync(int usuarioId, int pagina, int? tamano);
        Task<Resultado<TransaccionResponseDto>> ObtenerPorIdAsync(int usuarioId, int id);
        Task<List<TransaccionResponseDto>> ObtenerPorUsuarioYFechaAsync(int usuarioId, DateOnly fechaInicio, DateOnly fechaFin);
        Task<List<TransaccionResponseDto>> ObtenerPorUsuarioYTipoAsync(int usuarioId, TipoTransaccion tipo);
        Task<List<TransaccionResponseDto>> ObtenerPorUsuarioYCategoriaAsync(int usuarioId, string categoria);
        Task<TransaccionResponseDto> CrearAsync(int usuarioId, TransaccionCreateDto dto);
        Task<Resultado<TransaccionResponseDto>> ActualizarAsync(int usuarioId, int id, TransaccionUpdateDto dto);
        Task<EstadoRecurso> EliminarAsync(int usuarioId, int id);
        Task<decimal> ObtenerTotalAsync(int usuarioId, TipoTransaccion tipo, int anio, int mes);
    }
}

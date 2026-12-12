using HoneyBack.DTOs;

namespace HoneyBack.Servicios
{
    public interface IMensajesContactoService
    {
        Task<List<MensajeContactoResponseDto>> ObtenerPorUsuarioAsync(int usuarioId);
        Task<PaginaDto<MensajeContactoResponseDto>> ObtenerPaginaAsync(int usuarioId, int pagina, int? tamano);
        Task<Resultado<MensajeContactoResponseDto>> ObtenerPorIdAsync(int usuarioId, int id);

        /// <summary>Sin usuario (envío anónimo) exige un reCAPTCHA válido.</summary>
        Task<MensajeContactoResponseDto> CrearAsync(int? usuarioId, MensajeContactoCreateDto dto, string? ip);

        Task<EstadoRecurso> EliminarAsync(int usuarioId, int id);
    }
}

using HoneyBack.DTOs;
using HoneyBack.Models;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Servicios
{
    public class MensajesContactoService : IMensajesContactoService
    {
        private readonly HoneyBalanceDbContext _context;
        private readonly IEmailService _emailService;
        private readonly IRecaptchaService _recaptchaService;
        private readonly ILogger<MensajesContactoService> _logger;

        public MensajesContactoService(
            HoneyBalanceDbContext context,
            IEmailService emailService,
            IRecaptchaService recaptchaService,
            ILogger<MensajesContactoService> logger)
        {
            _context = context;
            _emailService = emailService;
            _recaptchaService = recaptchaService;
            _logger = logger;
        }

        public async Task<List<MensajeContactoResponseDto>> ObtenerPorUsuarioAsync(int usuarioId) =>
            (await DelUsuario(usuarioId).ToListAsync()).Select(Mapear).ToList();

        public Task<PaginaDto<MensajeContactoResponseDto>> ObtenerPaginaAsync(int usuarioId, int pagina, int? tamano) =>
            DelUsuario(usuarioId)
                .ThenByDescending(m => m.ContactoId)
                .PaginarAsync(pagina, tamano, Mapear);

        public async Task<Resultado<MensajeContactoResponseDto>> ObtenerPorIdAsync(int usuarioId, int id) =>
            (await BuscarAsync(usuarioId, id)).Convertir(Mapear);

        public async Task<MensajeContactoResponseDto> CrearAsync(int? usuarioId, MensajeContactoCreateDto dto, string? ip)
        {
            if (!usuarioId.HasValue && !await _recaptchaService.ValidarTokenAsync(dto.RecaptchaToken ?? string.Empty))
            {
                _logger.LogWarning("Mensaje de contacto rechazado: reCAPTCHA inválido ip={IP}", ip);
                throw new ReglaNegocioException("Verificación reCAPTCHA fallida. Intenta de nuevo.");
            }

            var mensaje = new MensajesContacto
            {
                Nombre = dto.Nombre.Trim(),
                Email = dto.Email.Trim().ToLower(),
                Mensaje = dto.Mensaje.Trim(),
                FechaEnvio = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified),
                UsuarioId = usuarioId
            };

            _context.MensajesContactos.Add(mensaje);
            await _context.SaveChangesAsync();
            _logger.LogInformation(
                "Nuevo mensaje de contacto guardado. Id={ContactoId} De={Email} UsuarioId={UsuarioId}",
                mensaje.ContactoId, mensaje.Email, usuarioId?.ToString() ?? "anónimo");

            // Se notifica a soporte sin esperar el envío, para no retrasar la respuesta al cliente.
            _ = _emailService.SendContactNotificationAsync(mensaje.Nombre, mensaje.Email, mensaje.Mensaje)
                .ContinueWith(t =>
                {
                    if (t.IsFaulted)
                        _logger.LogError(t.Exception, "Error al enviar notificación de contacto para Id={ContactoId}", mensaje.ContactoId);
                });

            return Mapear(mensaje);
        }

        public async Task<EstadoRecurso> EliminarAsync(int usuarioId, int id)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } mensaje)
                return busqueda.Estado;

            _context.MensajesContactos.Remove(mensaje);
            await _context.SaveChangesAsync();
            return EstadoRecurso.Correcto;
        }

        private IOrderedQueryable<MensajesContacto> DelUsuario(int usuarioId) =>
            _context.MensajesContactos
                .AsNoTracking()
                .Where(m => m.UsuarioId == usuarioId)
                .OrderByDescending(m => m.FechaEnvio);

        /// <summary>Un mensaje anónimo no tiene usuario, así que resulta ajeno para cualquiera: solo se consulta desde el panel de administración.</summary>
        private async Task<Resultado<MensajesContacto>> BuscarAsync(int usuarioId, int id)
        {
            var mensaje = await _context.MensajesContactos.FindAsync(id);
            if (mensaje == null)
                return EstadoRecurso.NoEncontrado;

            return mensaje.UsuarioId == usuarioId ? mensaje : EstadoRecurso.Ajeno;
        }

        private static MensajeContactoResponseDto Mapear(MensajesContacto mensaje) => new()
        {
            ContactoId = mensaje.ContactoId,
            Nombre = mensaje.Nombre,
            Email = mensaje.Email,
            Mensaje = mensaje.Mensaje,
            Asunto = mensaje.Asunto,
            FechaEnvio = mensaje.FechaEnvio,
            Leido = mensaje.Leido,
            Respuesta = mensaje.Respuesta,
            FechaRespuesta = mensaje.FechaRespuesta
        };
    }
}

using HoneyBack.DTOs;
using HoneyBack.Models;
using HoneyBack.Servicios;
using HoneyBack.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HoneyBack.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class MensajesContactoController : ControllerBase
    {
        private readonly IMensajesContactoService _mensajesService;
        private readonly IEmailService _emailService;
        private readonly IRecaptchaService _recaptchaService;
        private readonly ILogger<MensajesContactoController> _logger;

        public MensajesContactoController(
            IMensajesContactoService mensajesService,
            IEmailService emailService,
            IRecaptchaService recaptchaService,
            ILogger<MensajesContactoController> logger)
        {
            _mensajesService = mensajesService;
            _emailService = emailService;
            _recaptchaService = recaptchaService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<MensajeContactoResponseDto>>> ObtenerTodos()
        {
            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { mensaje = "Usuario no autenticado" });

            var mensajes = await _mensajesService.ObtenerPorUsuarioAsync(userId.Value);
            return Ok(mensajes.Select(MapToDto));
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<MensajeContactoResponseDto>> ObtenerPorId(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { mensaje = "Usuario no autenticado" });

            var mensaje = await _mensajesService.ObtenerPorIdAsync(id);
            if (mensaje == null)
                return NotFound(new { mensaje = "Mensaje no encontrado" });

            // Los mensajes anónimos solo se consultan desde el panel de administración.
            if (mensaje.UsuarioId != userId.Value)
                return Forbid();

            return Ok(MapToDto(mensaje));
        }

        [HttpPost]
        [AllowAnonymous]
        [EnableRateLimiting("contacto")]
        public async Task<ActionResult<MensajeContactoResponseDto>> Crear([FromBody] MensajeContactoCreateDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { mensaje = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos inválidos" });

            var userId = User.GetUserId();
            if (!userId.HasValue)
            {
                var captchaValido = await _recaptchaService.ValidarTokenAsync(request.RecaptchaToken ?? string.Empty);
                if (!captchaValido)
                {
                    _logger.LogWarning("Mensaje de contacto rechazado: reCAPTCHA inválido ip={IP}", HttpContext.Connection.RemoteIpAddress);
                    return BadRequest(new { mensaje = "Verificación reCAPTCHA fallida. Intenta de nuevo." });
                }
            }

            var nombre = request.Nombre.Trim();
            var email = request.Email.Trim().ToLower();
            var mensajeTexto = request.Mensaje.Trim();

            var entidad = new MensajesContacto
            {
                Nombre = nombre,
                Email = email,
                Mensaje = mensajeTexto,
                FechaEnvio = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified),
                UsuarioId = userId
            };

            var nuevoMensaje = await _mensajesService.CrearAsync(entidad);
            _logger.LogInformation(
                "Nuevo mensaje de contacto guardado. Id={ContactoId} De={Email} UsuarioId={UsuarioId}",
                nuevoMensaje.ContactoId, email, userId?.ToString() ?? "anónimo");

            // Notificar a soporte sin bloquear la respuesta al cliente
            _ = _emailService.SendContactNotificationAsync(nombre, email, mensajeTexto)
                .ContinueWith(t =>
                {
                    if (t.IsFaulted)
                        _logger.LogError(t.Exception, "Error al enviar notificación de contacto para Id={ContactoId}", nuevoMensaje.ContactoId);
                });

            return CreatedAtAction(nameof(ObtenerPorId), new { id = nuevoMensaje.ContactoId }, MapToDto(nuevoMensaje));
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Eliminar(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { mensaje = "Usuario no autenticado" });

            var mensaje = await _mensajesService.ObtenerPorIdAsync(id);
            if (mensaje == null)
                return NotFound(new { mensaje = "Mensaje no encontrado" });

            if (mensaje.UsuarioId != userId.Value)
                return Forbid();

            await _mensajesService.EliminarAsync(id);
            return Ok(new { mensaje = "Mensaje eliminado exitosamente" });
        }

        private static MensajeContactoResponseDto MapToDto(MensajesContacto mensaje) => new()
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

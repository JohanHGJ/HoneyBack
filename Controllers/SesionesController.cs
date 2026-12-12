using HoneyBack.DTOs;
using HoneyBack.Extensions;
using HoneyBack.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace HoneyBack.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class SesionesController : ControllerBase
    {
        private readonly ISesionesService _sesionesService;

        public SesionesController(ISesionesService sesionesService)
        {
            _sesionesService = sesionesService;
        }

        private int UsuarioId => User.GetUserIdRequired();

        [HttpGet]
        public async Task<ActionResult<IEnumerable<SesionResponseDto>>> ObtenerTodos() =>
            Ok(await _sesionesService.ObtenerPorUsuarioAsync(UsuarioId));

        [HttpGet("{id:long}")]
        public async Task<ActionResult<SesionResponseDto>> ObtenerPorId(long id)
        {
            var resultado = await _sesionesService.ObtenerPorIdAsync(UsuarioId, id);
            return Rechazo(resultado.Estado) ?? Ok(resultado.Valor);
        }

        [HttpGet("usuario/{usuarioId:int}")]
        public async Task<ActionResult<IEnumerable<SesionResponseDto>>> ObtenerPorUsuario(int usuarioId)
        {
            if (usuarioId != UsuarioId)
                return Forbid();

            return Ok(await _sesionesService.ObtenerPorUsuarioAsync(usuarioId));
        }

        [HttpPost]
        public async Task<ActionResult<SesionResponseDto>> Crear([FromBody] SesionCreateDto sesionDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (sesionDto.UsuarioId != UsuarioId)
                return Forbid();

            var creada = await _sesionesService.CrearAsync(
                UsuarioId,
                sesionDto,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                Request.Headers.UserAgent.ToString());
            return CreatedAtAction(nameof(ObtenerPorId), new { id = creada.SesionId }, creada);
        }

        [HttpPost("validar")]
        [AllowAnonymous]
        public async Task<ActionResult> ValidarToken([FromBody] JsonElement payload)
        {
            string? token = null;

            if (payload.ValueKind == JsonValueKind.String)
            {
                token = payload.GetString();
            }
            else if (payload.ValueKind == JsonValueKind.Object)
            {
                if (payload.TryGetProperty("token", out var tokenProp))
                    token = tokenProp.GetString();
                else if (payload.TryGetProperty("tokenSesion", out var tokenSesionProp))
                    token = tokenSesionProp.GetString();
            }

            if (string.IsNullOrWhiteSpace(token))
                return BadRequest(new { mensaje = "Token no proporcionado" });

            var esValido = await _sesionesService.ValidarTokenAsync(token);
            return Ok(new
            {
                valido = esValido,
                mensaje = esValido ? "Token válido" : "Token inválido o expirado"
            });
        }

        [HttpPost("limpiar-expiradas")]
        public async Task<ActionResult> LimpiarSesionesExpiradas()
        {
            await _sesionesService.LimpiarSesionesExpiradasAsync();
            return Ok(new { mensaje = "Sesiones expiradas limpiadas exitosamente" });
        }

        [HttpDelete("{id:long}")]
        public async Task<ActionResult> Eliminar(long id) =>
            Rechazo(await _sesionesService.EliminarAsync(UsuarioId, id))
                ?? Ok(new { mensaje = "Sesion eliminada exitosamente" });

        private ActionResult? Rechazo(EstadoRecurso estado) => estado switch
        {
            EstadoRecurso.NoEncontrado => NotFound(new { mensaje = "Sesion no encontrada" }),
            EstadoRecurso.Ajeno => Forbid(),
            _ => null
        };
    }
}

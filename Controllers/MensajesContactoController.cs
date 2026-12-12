using System.ComponentModel.DataAnnotations;
using HoneyBack.DTOs;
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

        public MensajesContactoController(IMensajesContactoService mensajesService)
        {
            _mensajesService = mensajesService;
        }

        private int UsuarioId => User.GetUserIdRequired();

        [HttpGet]
        public async Task<ActionResult<IEnumerable<MensajeContactoResponseDto>>> ObtenerTodos(
            [FromQuery, Range(1, int.MaxValue, ErrorMessage = "pagina debe ser mayor o igual a 1")] int? pagina,
            [FromQuery] int? tamano)
        {
            if (pagina.HasValue)
                return Ok(await _mensajesService.ObtenerPaginaAsync(UsuarioId, pagina.Value, tamano));

            return Ok(await _mensajesService.ObtenerPorUsuarioAsync(UsuarioId));
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<MensajeContactoResponseDto>> ObtenerPorId(int id)
        {
            var resultado = await _mensajesService.ObtenerPorIdAsync(UsuarioId, id);
            return Rechazo(resultado.Estado) ?? Ok(resultado.Valor);
        }

        [HttpPost]
        [AllowAnonymous]
        [EnableRateLimiting("contacto")]
        public async Task<ActionResult<MensajeContactoResponseDto>> Crear([FromBody] MensajeContactoCreateDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { mensaje = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos inválidos" });

            var creado = await _mensajesService.CrearAsync(User.GetUserId(), request, HttpContext.Connection.RemoteIpAddress?.ToString());
            return CreatedAtAction(nameof(ObtenerPorId), new { id = creado.ContactoId }, creado);
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Eliminar(int id) =>
            Rechazo(await _mensajesService.EliminarAsync(UsuarioId, id))
                ?? Ok(new { mensaje = "Mensaje eliminado exitosamente" });

        private ActionResult? Rechazo(EstadoRecurso estado) => estado switch
        {
            EstadoRecurso.NoEncontrado => NotFound(new { mensaje = "Mensaje no encontrado" }),
            EstadoRecurso.Ajeno => Forbid(),
            _ => null
        };
    }
}

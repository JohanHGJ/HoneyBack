using System.ComponentModel.DataAnnotations;
using HoneyBack.Servicios;
using HoneyBack.DTOs;
using HoneyBack.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoneyBack.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class MetasAhorroController : ControllerBase
    {
        private readonly IMetasAhorroService _metasService;

        public MetasAhorroController(IMetasAhorroService metasService)
        {
            _metasService = metasService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<MetaAhorroResponseDto>>> ObtenerMisMetas(
            [FromQuery, Range(1, int.MaxValue, ErrorMessage = "pagina debe ser mayor o igual a 1")] int? pagina,
            [FromQuery] int? tamano)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            if (pagina.HasValue)
                return Ok(await _metasService.ObtenerPaginaAsync(userId.Value, pagina.Value, tamano));

            return Ok(await _metasService.ObtenerPorUsuarioAsync(userId.Value));
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<MetaAhorroResponseDto>> ObtenerPorId(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            var resultado = await _metasService.ObtenerPorIdAsync(userId.Value, id);
            return Rechazo(resultado.Estado) ?? Ok(resultado.Valor);
        }

        [HttpGet("usuario/{usuarioId}")]
        public async Task<ActionResult<IEnumerable<MetaAhorroResponseDto>>> ObtenerPorUsuario(int usuarioId)
        {
            var tokenUserId = User.GetUserId();
            if (!tokenUserId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            if (usuarioId != tokenUserId.Value)
                return Forbid();

            return Ok(await _metasService.ObtenerPorUsuarioAsync(usuarioId));
        }

        [HttpGet("usuario/{usuarioId}/activas")]
        public async Task<ActionResult<IEnumerable<MetaAhorroResponseDto>>> ObtenerActivasPorUsuario(int usuarioId)
        {
            var tokenUserId = User.GetUserId();
            if (!tokenUserId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            if (usuarioId != tokenUserId.Value)
                return Forbid();

            return Ok(await _metasService.ObtenerActivasPorUsuarioAsync(usuarioId));
        }

        [HttpGet("usuario/{usuarioId}/completadas")]
        public async Task<ActionResult<IEnumerable<MetaAhorroResponseDto>>> ObtenerCompletadasPorUsuario(int usuarioId)
        {
            var tokenUserId = User.GetUserId();
            if (!tokenUserId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            if (usuarioId != tokenUserId.Value)
                return Forbid();

            return Ok(await _metasService.ObtenerCompletadasPorUsuarioAsync(usuarioId));
        }

        [HttpPost]
        public async Task<ActionResult<MetaAhorroResponseDto>> Crear([FromBody] MetaAhorroCreateDto metaDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            var creada = await _metasService.CrearAsync(userId.Value, metaDto);
            return CreatedAtAction(nameof(ObtenerPorId), new { id = creada.MetaId }, creada);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<MetaAhorroResponseDto>> Actualizar(int id, [FromBody] MetaAhorroUpdateDto metaDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            var resultado = await _metasService.ActualizarAsync(userId.Value, id, metaDto);
            return Rechazo(resultado.Estado) ?? Ok(resultado.Valor);
        }

        [HttpPatch("{id}/monto")]
        public async Task<ActionResult<MetaAhorroResponseDto>> ActualizarMonto(int id, [FromBody] decimal nuevoMonto)
        {
            if (nuevoMonto < 0)
                return BadRequest(new { message = "El monto no puede ser negativo" });

            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            var resultado = await _metasService.ActualizarMontoAsync(userId.Value, id, nuevoMonto);
            return Rechazo(resultado.Estado) ?? Ok(resultado.Valor);
        }

        [HttpPost("{id}/completar")]
        public async Task<ActionResult> MarcarComoCompletada(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            return Rechazo(await _metasService.MarcarComoCompletadaAsync(userId.Value, id))
                ?? Ok(new { message = "Meta marcada como completada exitosamente" });
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Eliminar(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            return Rechazo(await _metasService.EliminarAsync(userId.Value, id))
                ?? Ok(new { message = "Meta eliminada exitosamente" });
        }

        private ActionResult? Rechazo(EstadoRecurso estado) => estado switch
        {
            EstadoRecurso.NoEncontrado => NotFound(new { message = "Meta no encontrada" }),
            EstadoRecurso.Ajeno => Forbid(),
            _ => null
        };
    }
}

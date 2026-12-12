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
    public class ConfiguracionesUsuarioController : ControllerBase
    {
        private readonly IConfiguracionesUsuarioService _configuracionesService;

        public ConfiguracionesUsuarioController(IConfiguracionesUsuarioService configuracionesService)
        {
            _configuracionesService = configuracionesService;
        }

        private int UsuarioId => User.GetUserIdRequired();

        [HttpGet]
        public async Task<ActionResult<ConfiguracionUsuarioResponseDto>> ObtenerMiConfiguracion()
        {
            var configuracion = await _configuracionesService.ObtenerPorUsuarioIdAsync(UsuarioId);
            if (configuracion == null)
                return NotFound(new { mensaje = "Configuracion no encontrada" });

            return Ok(configuracion);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ConfiguracionUsuarioResponseDto>> ObtenerPorId(int id)
        {
            var resultado = await _configuracionesService.ObtenerPorIdAsync(UsuarioId, id);
            return Rechazo(resultado.Estado) ?? Ok(resultado.Valor);
        }

        [HttpGet("usuario/{usuarioId}")]
        public async Task<ActionResult<ConfiguracionUsuarioResponseDto>> ObtenerPorUsuarioId(int usuarioId)
        {
            if (usuarioId != UsuarioId)
                return Forbid();

            var configuracion = await _configuracionesService.ObtenerPorUsuarioIdAsync(usuarioId);
            if (configuracion == null)
                return NotFound(new { mensaje = "Configuracion no encontrada para el usuario" });

            return Ok(configuracion);
        }

        [HttpPost]
        public async Task<ActionResult<ConfiguracionUsuarioResponseDto>> Crear([FromBody] ConfiguracionUsuarioCreateDto configuracionDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var resultado = await _configuracionesService.CrearAsync(UsuarioId, configuracionDto);
            if (resultado.Estado == EstadoRecurso.Conflicto)
                return Conflict(new { mensaje = "Ya existe una configuracion para este usuario" });

            return CreatedAtAction(nameof(ObtenerPorId), new { id = resultado.Valor!.ConfiguracionId }, resultado.Valor);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<ConfiguracionUsuarioResponseDto>> Actualizar(int id, [FromBody] ConfiguracionUsuarioUpdateDto configuracionDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var resultado = await _configuracionesService.ActualizarAsync(UsuarioId, id, configuracionDto);
            return Rechazo(resultado.Estado) ?? Ok(resultado.Valor);
        }

        [HttpPost("usuario/{usuarioId}/marcar-veterano")]
        public async Task<ActionResult> MarcarComoVeterano(int usuarioId)
        {
            if (usuarioId != UsuarioId)
                return Forbid();

            if (!await _configuracionesService.MarcarComoVeterano(usuarioId))
                return NotFound(new { mensaje = "Configuracion no encontrada" });

            return Ok(new { mensaje = "Usuario marcado como veterano exitosamente" });
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Eliminar(int id) =>
            Rechazo(await _configuracionesService.EliminarAsync(UsuarioId, id))
                ?? Ok(new { mensaje = "Configuracion eliminada exitosamente" });

        private ActionResult? Rechazo(EstadoRecurso estado) => estado switch
        {
            EstadoRecurso.NoEncontrado => NotFound(new { mensaje = "Configuracion no encontrada" }),
            EstadoRecurso.Ajeno => Forbid(),
            _ => null
        };
    }
}

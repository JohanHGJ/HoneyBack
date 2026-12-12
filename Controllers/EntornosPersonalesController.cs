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
    public class EntornosPersonalesController : ControllerBase
    {
        private readonly IEntornosPersonalesService _entornosService;

        public EntornosPersonalesController(IEntornosPersonalesService entornosService)
        {
            _entornosService = entornosService;
        }

        private int UsuarioId => User.GetUserIdRequired();

        [HttpGet]
        public async Task<ActionResult<IEnumerable<EntornoPersonalResponseDto>>> ObtenerTodos() =>
            Ok(await _entornosService.ObtenerPorUsuarioAsync(UsuarioId));

        [HttpGet("modulo/{moduloClave}")]
        public async Task<ActionResult<IEnumerable<EntornoPersonalResponseDto>>> ObtenerPorModulo(string moduloClave) =>
            Ok(await _entornosService.ObtenerPorUsuarioYModuloAsync(UsuarioId, moduloClave));

        [HttpGet("{id}")]
        public async Task<ActionResult<EntornoPersonalResponseDto>> ObtenerPorId(int id)
        {
            var resultado = await _entornosService.ObtenerPorIdAsync(UsuarioId, id);
            return Rechazo(resultado.Estado) ?? Ok(resultado.Valor);
        }

        [HttpPost]
        public async Task<ActionResult<EntornoPersonalResponseDto>> Crear([FromBody] EntornoPersonalCreateDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var creado = await _entornosService.CrearAsync(UsuarioId, dto);
            return CreatedAtAction(nameof(ObtenerPorId), new { id = creado.EntornoId }, creado);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<EntornoPersonalResponseDto>> Actualizar(int id, [FromBody] EntornoPersonalUpdateDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var resultado = await _entornosService.ActualizarAsync(UsuarioId, id, dto);
            return Rechazo(resultado.Estado) ?? Ok(resultado.Valor);
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Eliminar(int id) =>
            Rechazo(await _entornosService.EliminarAsync(UsuarioId, id)) ?? NoContent();

        [HttpDelete("modulo/{moduloClave}")]
        public async Task<ActionResult> LimpiarModulo(string moduloClave)
        {
            var eliminados = await _entornosService.EliminarTodosPorModuloAsync(UsuarioId, moduloClave);
            return Ok(new { mensaje = $"{eliminados} registros eliminados", eliminados });
        }

        private ActionResult? Rechazo(EstadoRecurso estado) => estado switch
        {
            EstadoRecurso.NoEncontrado => NotFound(new { mensaje = "Entorno no encontrado" }),
            EstadoRecurso.Ajeno => Forbid(),
            _ => null
        };
    }
}

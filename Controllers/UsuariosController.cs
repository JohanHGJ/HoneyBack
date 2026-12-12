using HoneyBack.DTOs;
using HoneyBack.Extensions;
using HoneyBack.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoneyBack.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class UsuariosController : ControllerBase
    {
        private readonly IUsuariosService _usuariosService;

        public UsuariosController(IUsuariosService usuariosService)
        {
            _usuariosService = usuariosService;
        }

        private int UsuarioId => User.GetUserIdRequired();

        [HttpGet]
        public async Task<ActionResult<IEnumerable<UsuarioResponseDto>>> ObtenerTodos()
        {
            // Sin roles de administrador, exponemos solo el perfil del usuario autenticado.
            var usuario = await _usuariosService.ObtenerPorIdAsync(UsuarioId);
            return Ok(usuario == null ? Array.Empty<UsuarioResponseDto>() : new[] { usuario });
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<UsuarioResponseDto>> ObtenerPorId(int id)
        {
            if (id != UsuarioId)
                return Forbid();

            var usuario = await _usuariosService.ObtenerPorIdAsync(id);
            if (usuario == null)
                return NoEncontrado();

            return Ok(usuario);
        }

        [HttpGet("email/{email}")]
        public async Task<ActionResult<UsuarioResponseDto>> ObtenerPorEmail(string email)
        {
            var resultado = await _usuariosService.ObtenerPorEmailAsync(UsuarioId, email);
            return resultado.Estado switch
            {
                EstadoRecurso.NoEncontrado => NoEncontrado(),
                EstadoRecurso.Ajeno => Forbid(),
                _ => Ok(resultado.Valor)
            };
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<UsuarioResponseDto>> Actualizar(int id, [FromBody] UsuarioUpdateDto usuarioDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (id != UsuarioId)
                return Forbid();

            var resultado = await _usuariosService.ActualizarAsync(id, usuarioDto);
            return resultado.Estado switch
            {
                EstadoRecurso.NoEncontrado => NoEncontrado(),
                EstadoRecurso.Conflicto => Conflict(new { mensaje = "El email ya está registrado por otro usuario" }),
                _ => Ok(resultado.Valor)
            };
        }

        private NotFoundObjectResult NoEncontrado() => NotFound(new { mensaje = "Usuario no encontrado" });
    }
}

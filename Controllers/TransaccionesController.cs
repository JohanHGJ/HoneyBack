using System.ComponentModel.DataAnnotations;
using HoneyBack.Models;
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
    public class TransaccionesController : ControllerBase
    {
        private readonly ITransaccionesService _transaccionesService;

        public TransaccionesController(ITransaccionesService transaccionesService)
        {
            _transaccionesService = transaccionesService;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<TransaccionResponseDto>>> ObtenerMisTransacciones(
            [FromQuery, Range(1, int.MaxValue, ErrorMessage = "pagina debe ser mayor o igual a 1")] int? pagina,
            [FromQuery] int? tamano)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            if (pagina.HasValue)
                return Ok(await _transaccionesService.ObtenerPaginaAsync(userId.Value, pagina.Value, tamano));

            return Ok(await _transaccionesService.ObtenerPorUsuarioAsync(userId.Value));
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<TransaccionResponseDto>> ObtenerPorId(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            var resultado = await _transaccionesService.ObtenerPorIdAsync(userId.Value, id);
            return Rechazo(resultado.Estado) ?? Ok(resultado.Valor);
        }

        [HttpGet("usuario/{usuarioId}")]
        public async Task<ActionResult<IEnumerable<TransaccionResponseDto>>> ObtenerPorUsuario(int usuarioId)
        {
            var tokenUserId = User.GetUserId();
            if (!tokenUserId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            if (usuarioId != tokenUserId.Value)
                return Forbid();

            return Ok(await _transaccionesService.ObtenerPorUsuarioAsync(usuarioId));
        }

        [HttpGet("usuario/{usuarioId}/tipo/{tipo}")]
        public async Task<ActionResult<IEnumerable<TransaccionResponseDto>>> ObtenerPorTipo(int usuarioId, string tipo)
        {
            var tokenUserId = User.GetUserId();
            if (!tokenUserId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            if (usuarioId != tokenUserId.Value)
                return Forbid();

            if (TipoTransaccionTexto.Leer(tipo) is not { } tipoTransaccion)
                return BadRequest(new { message = "Tipo debe ser 'ingreso' o 'gasto'" });

            return Ok(await _transaccionesService.ObtenerPorUsuarioYTipoAsync(usuarioId, tipoTransaccion));
        }

        [HttpGet("usuario/{usuarioId}/categoria/{categoria}")]
        public async Task<ActionResult<IEnumerable<TransaccionResponseDto>>> ObtenerPorCategoria(int usuarioId, string categoria)
        {
            var tokenUserId = User.GetUserId();
            if (!tokenUserId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            if (usuarioId != tokenUserId.Value)
                return Forbid();

            return Ok(await _transaccionesService.ObtenerPorUsuarioYCategoriaAsync(usuarioId, categoria));
        }

        [HttpGet("usuario/{usuarioId}/periodo")]
        public async Task<ActionResult<IEnumerable<TransaccionResponseDto>>> ObtenerPorPeriodo(
            int usuarioId,
            [FromQuery] string fechaInicio,
            [FromQuery] string fechaFin)
        {
            var tokenUserId = User.GetUserId();
            if (!tokenUserId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            if (usuarioId != tokenUserId.Value)
                return Forbid();

            if (!DateOnly.TryParse(fechaInicio, out var inicio))
                return BadRequest(new { message = "fechaInicio inválida. Formato esperado: YYYY-MM-DD" });

            if (!DateOnly.TryParse(fechaFin, out var fin))
                return BadRequest(new { message = "fechaFin inválida. Formato esperado: YYYY-MM-DD" });

            if (inicio > fin)
                return BadRequest(new { message = "fechaInicio no puede ser posterior a fechaFin" });

            return Ok(await _transaccionesService.ObtenerPorUsuarioYFechaAsync(usuarioId, inicio, fin));
        }

        [HttpPost]
        public async Task<ActionResult<TransaccionResponseDto>> Crear([FromBody] TransaccionCreateDto transaccionDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            var creada = await _transaccionesService.CrearAsync(userId.Value, transaccionDto);
            return CreatedAtAction(nameof(ObtenerPorId), new { id = creada.TransaccionId }, creada);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<TransaccionResponseDto>> Actualizar(int id, [FromBody] TransaccionUpdateDto transaccionDto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            var resultado = await _transaccionesService.ActualizarAsync(userId.Value, id, transaccionDto);
            return Rechazo(resultado.Estado) ?? Ok(resultado.Valor);
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Eliminar(int id)
        {
            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            return Rechazo(await _transaccionesService.EliminarAsync(userId.Value, id)) ?? NoContent();
        }

        [HttpGet("usuario/{usuarioId}/resumen/{anio}/{mes}")]
        public async Task<ActionResult> ObtenerResumenMensual(int usuarioId, int anio, int mes)
        {
            var tokenUserId = User.GetUserId();
            if (!tokenUserId.HasValue)
                return Unauthorized(new { message = "Usuario no autenticado" });

            if (usuarioId != tokenUserId.Value)
                return Forbid();

            if (mes < 1 || mes > 12)
                return BadRequest(new { message = "El mes debe estar entre 1 y 12" });

            if (anio < 2000 || anio > 2100)
                return BadRequest(new { message = "El año debe estar entre 2000 y 2100" });

            var totalIngresos = await _transaccionesService.ObtenerTotalAsync(usuarioId, TipoTransaccion.Ingreso, anio, mes);
            var totalGastos = await _transaccionesService.ObtenerTotalAsync(usuarioId, TipoTransaccion.Gasto, anio, mes);

            return Ok(new
            {
                anio,
                mes,
                totalIngresos,
                totalGastos,
                balance = totalIngresos - totalGastos
            });
        }

        private ActionResult? Rechazo(EstadoRecurso estado) => estado switch
        {
            EstadoRecurso.NoEncontrado => NotFound(new { message = "Transaccion no encontrada" }),
            EstadoRecurso.Ajeno => Forbid(),
            _ => null
        };
    }
}

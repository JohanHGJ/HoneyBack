using HoneyBack.DTOs.Empresa;
using HoneyBack.Extensions;
using HoneyBack.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HoneyBack.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class EmpresaController : ControllerBase
    {
        private readonly IEmpresaService _empresa;

        public EmpresaController(IEmpresaService empresa)
        {
            _empresa = empresa;
        }

        private int UsuarioId => User.GetUserIdRequired();

        private ActionResult NoEncontrado() => NotFound(new { mensaje = "Registro no encontrado" });

        [HttpGet]
        public async Task<ActionResult<EmpresaDatosDto>> Obtener() =>
            Ok(await _empresa.ObtenerDatosAsync(UsuarioId));

        [HttpPut("configuracion")]
        public async Task<ActionResult<EmpresaConfiguracionDto>> GuardarConfiguracion([FromBody] EmpresaConfiguracionDto dto) =>
            Ok(await _empresa.GuardarConfiguracionAsync(UsuarioId, dto));

        [HttpPost("importar")]
        [RequestSizeLimit(5_000_000)]
        public async Task<ActionResult<EmpresaDatosDto>> Importar([FromBody] EmpresaImportarDto dto)
        {
            if (!await _empresa.ImportarAsync(UsuarioId, dto))
                return Conflict(new { mensaje = "La empresa ya tiene datos guardados" });
            return Ok(await _empresa.ObtenerDatosAsync(UsuarioId));
        }

        [HttpPost("cuentas")]
        public async Task<ActionResult<EmpresaCuentaDto>> CrearCuenta([FromBody] EmpresaCuentaGuardarDto dto) =>
            Ok(await _empresa.CrearCuentaAsync(UsuarioId, dto));

        [HttpPut("cuentas/{id:guid}")]
        public async Task<ActionResult<EmpresaCuentaDto>> ActualizarCuenta(Guid id, [FromBody] EmpresaCuentaGuardarDto dto)
        {
            var cuenta = await _empresa.ActualizarCuentaAsync(UsuarioId, id, dto);
            return cuenta is null ? NoEncontrado() : Ok(cuenta);
        }

        [HttpDelete("cuentas/{id:guid}")]
        public async Task<ActionResult> EliminarCuenta(Guid id) =>
            await _empresa.EliminarCuentaAsync(UsuarioId, id) ? NoContent() : NoEncontrado();

        [HttpPost("ingresos")]
        public async Task<ActionResult<EmpresaResultadoDto>> CrearIngreso([FromBody] EmpresaIngresoGuardarDto dto) =>
            Ok(await _empresa.CrearIngresoAsync(UsuarioId, dto));

        [HttpPut("ingresos/{id:guid}")]
        public async Task<ActionResult<EmpresaResultadoDto>> ActualizarIngreso(Guid id, [FromBody] EmpresaIngresoGuardarDto dto)
        {
            var resultado = await _empresa.ActualizarIngresoAsync(UsuarioId, id, dto);
            return resultado is null ? NoEncontrado() : Ok(resultado);
        }

        [HttpDelete("ingresos/{id:guid}")]
        public async Task<ActionResult<EmpresaResultadoDto>> EliminarIngreso(Guid id)
        {
            var resultado = await _empresa.EliminarIngresoAsync(UsuarioId, id);
            return resultado is null ? NoEncontrado() : Ok(resultado);
        }

        [HttpPost("gastos")]
        public async Task<ActionResult<EmpresaResultadoDto>> CrearGasto([FromBody] EmpresaGastoGuardarDto dto) =>
            Ok(await _empresa.CrearGastoAsync(UsuarioId, dto));

        [HttpPut("gastos/{id:guid}")]
        public async Task<ActionResult<EmpresaResultadoDto>> ActualizarGasto(Guid id, [FromBody] EmpresaGastoGuardarDto dto)
        {
            var resultado = await _empresa.ActualizarGastoAsync(UsuarioId, id, dto);
            return resultado is null ? NoEncontrado() : Ok(resultado);
        }

        [HttpDelete("gastos/{id:guid}")]
        public async Task<ActionResult<EmpresaResultadoDto>> EliminarGasto(Guid id)
        {
            var resultado = await _empresa.EliminarGastoAsync(UsuarioId, id);
            return resultado is null ? NoEncontrado() : Ok(resultado);
        }

        [HttpPost("facturas")]
        public async Task<ActionResult<EmpresaFacturaDto>> CrearFactura([FromBody] EmpresaFacturaGuardarDto dto) =>
            Ok(await _empresa.CrearFacturaAsync(UsuarioId, dto));

        [HttpPut("facturas/{id:guid}")]
        public async Task<ActionResult<EmpresaFacturaDto>> ActualizarFactura(Guid id, [FromBody] EmpresaFacturaGuardarDto dto)
        {
            var factura = await _empresa.ActualizarFacturaAsync(UsuarioId, id, dto);
            return factura is null ? NoEncontrado() : Ok(factura);
        }

        [HttpDelete("facturas/{id:guid}")]
        public async Task<ActionResult> EliminarFactura(Guid id) =>
            await _empresa.EliminarFacturaAsync(UsuarioId, id) ? NoContent() : NoEncontrado();

        [HttpPost("facturas/{id:guid}/pagar")]
        public async Task<ActionResult<EmpresaResultadoDto>> PagarFactura(Guid id, [FromBody] EmpresaPagarFacturaDto dto)
        {
            var resultado = await _empresa.PagarFacturaAsync(UsuarioId, id, dto.CuentaId, dto.IngresoId);
            return resultado is null ? NoEncontrado() : Ok(resultado);
        }
    }
}

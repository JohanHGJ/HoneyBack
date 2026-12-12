using System.Text.Json;
using HoneyBack.Extensions;
using HoneyBack.Reportes;
using HoneyBack.Reportes.Proveedores;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HoneyBack.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [EnableRateLimiting("reportes")]
    public class ReportesController : ControllerBase
    {
        private readonly IEnumerable<IReporteProveedor> _proveedores;
        private readonly IEnumerable<IReporteRenderer> _renderers;
        private readonly EntornoReporte _entornos;

        public ReportesController(IEnumerable<IReporteProveedor> proveedores, IEnumerable<IReporteRenderer> renderers, EntornoReporte entornos)
        {
            _proveedores = proveedores;
            _renderers = renderers;
            _entornos = entornos;
        }

        [HttpGet("{tipo}")]
        public async Task<IActionResult> Descargar(string tipo, [FromQuery] string formato = "pdf",
            [FromQuery] DateOnly? desde = null, [FromQuery] DateOnly? hasta = null, [FromQuery] int? id = null)
        {
            var proveedor = _proveedores.FirstOrDefault(p => p.Tipo.Equals(tipo, StringComparison.OrdinalIgnoreCase));
            var renderer = Renderer(formato);
            if (proveedor is null) return NotFound(new { mensaje = "Ese reporte no existe" });
            if (renderer is null) return BadRequest(new { mensaje = "El formato debe ser pdf o xlsx" });

            var documento = await proveedor.GenerarAsync(new ReporteFiltro(User.GetUserIdRequired(), desde, hasta, id));
            return documento is null ? NotFound(new { mensaje = "No se encontró el registro" }) : Archivo(documento, renderer);
        }

        /// <summary>Reporte de una calculadora con los resultados que el navegador tiene en pantalla; no se guardan.</summary>
        [HttpPost("entorno/{clave}")]
        [RequestSizeLimit(512_000)]
        public async Task<IActionResult> DesdeDatos(string clave, [FromBody] JsonElement datos, [FromQuery] string formato = "pdf")
        {
            var renderer = Renderer(formato);
            if (!EntornoReporte.EsModulo(clave)) return NotFound(new { mensaje = "Ese reporte no existe" });
            if (renderer is null) return BadRequest(new { mensaje = "El formato debe ser pdf o xlsx" });

            return Archivo(await _entornos.DesdeDatosAsync(User.GetUserIdRequired(), clave, datos), renderer);
        }

        private IReporteRenderer? Renderer(string formato) =>
            _renderers.FirstOrDefault(r => r.Formato.Equals(formato, StringComparison.OrdinalIgnoreCase));

        private FileContentResult Archivo(ReporteDocumento documento, IReporteRenderer renderer) =>
            File(renderer.Renderizar(documento), renderer.ContentType, documento.NombreArchivo(renderer.Formato));
    }
}

using HoneyBack.DTOs;
using HoneyBack.Models;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Servicios
{
    public class EntornosPersonalesService : IEntornosPersonalesService
    {
        private const int MaxRegistrosPorModulo = 50;

        private static readonly HashSet<string> ModulosValidos = new(StringComparer.OrdinalIgnoreCase)
        {
            "presupuesto", "ahorro-meta", "deudas",
            "gastos-hormiga", "fondo-emergencia", "suscripciones"
        };

        private readonly HoneyBalanceDbContext _context;
        private readonly ILogger<EntornosPersonalesService> _logger;

        public EntornosPersonalesService(HoneyBalanceDbContext context, ILogger<EntornosPersonalesService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<List<EntornoPersonalResponseDto>> ObtenerPorUsuarioAsync(int usuarioId)
        {
            var entornos = await _context.EntornosPersonales
                .Where(e => e.UsuarioId == usuarioId)
                .OrderByDescending(e => e.FechaActualizacion)
                .ToListAsync();
            return entornos.Select(Mapear).ToList();
        }

        public async Task<List<EntornoPersonalResponseDto>> ObtenerPorUsuarioYModuloAsync(int usuarioId, string moduloClave)
        {
            if (!ModulosValidos.Contains(moduloClave))
                throw new ReglaNegocioException($"Modulo '{moduloClave}' no es valido. Modulos validos: {string.Join(", ", ModulosValidos)}");

            var entornos = await _context.EntornosPersonales
                .Where(e => e.UsuarioId == usuarioId && e.ModuloClave == moduloClave.ToLower())
                .OrderByDescending(e => e.FechaActualizacion)
                .ToListAsync();
            return entornos.Select(Mapear).ToList();
        }

        public async Task<Resultado<EntornoPersonalResponseDto>> ObtenerPorIdAsync(int usuarioId, int id) =>
            (await BuscarAsync(usuarioId, id)).Convertir(Mapear);

        public async Task<EntornoPersonalResponseDto> CrearAsync(int usuarioId, EntornoPersonalCreateDto dto)
        {
            ValidarModulo(dto.ModuloClave);

            var registros = await _context.EntornosPersonales
                .CountAsync(e => e.UsuarioId == usuarioId && e.ModuloClave == dto.ModuloClave.ToLower());
            if (registros >= MaxRegistrosPorModulo)
                throw new ReglaNegocioException($"Limite de {MaxRegistrosPorModulo} registros por modulo alcanzado");

            var ahora = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
            var entorno = new EntornoPersonal
            {
                UsuarioId = usuarioId,
                ModuloClave = dto.ModuloClave.ToLower(),
                Titulo = dto.Titulo,
                Subtitulo = dto.Subtitulo,
                ValorPrincipal = dto.ValorPrincipal,
                Etiqueta = dto.Etiqueta,
                DatosJson = dto.DatosJson,
                FechaCreacion = ahora,
                FechaActualizacion = ahora
            };

            _context.EntornosPersonales.Add(entorno);
            await _context.SaveChangesAsync();
            return Mapear(entorno);
        }

        public async Task<Resultado<EntornoPersonalResponseDto>> ActualizarAsync(int usuarioId, int id, EntornoPersonalUpdateDto dto)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } entorno)
                return busqueda.Estado;

            entorno.Titulo = dto.Titulo ?? entorno.Titulo;
            entorno.Subtitulo = dto.Subtitulo ?? entorno.Subtitulo;
            entorno.ValorPrincipal = dto.ValorPrincipal ?? entorno.ValorPrincipal;
            entorno.Etiqueta = dto.Etiqueta ?? entorno.Etiqueta;
            entorno.DatosJson = dto.DatosJson ?? entorno.DatosJson;
            entorno.FechaActualizacion = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);

            await _context.SaveChangesAsync();
            return Mapear(entorno);
        }

        public async Task<EstadoRecurso> EliminarAsync(int usuarioId, int id)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } entorno)
                return busqueda.Estado;

            _context.EntornosPersonales.Remove(entorno);
            await _context.SaveChangesAsync();
            return EstadoRecurso.Correcto;
        }

        public async Task<int> EliminarTodosPorModuloAsync(int usuarioId, string moduloClave)
        {
            ValidarModulo(moduloClave);

            var eliminados = await _context.EntornosPersonales
                .Where(e => e.UsuarioId == usuarioId && e.ModuloClave == moduloClave.ToLower())
                .ExecuteDeleteAsync();
            _logger.LogWarning("LimpiarModulo: usuarioId={UserId} modulo={Modulo} eliminados={Eliminados}", usuarioId, moduloClave, eliminados);
            return eliminados;
        }

        private static void ValidarModulo(string moduloClave)
        {
            if (!ModulosValidos.Contains(moduloClave))
                throw new ReglaNegocioException($"Modulo '{moduloClave}' no es valido");
        }

        private async Task<Resultado<EntornoPersonal>> BuscarAsync(int usuarioId, int id)
        {
            var entorno = await _context.EntornosPersonales.FindAsync(id);
            if (entorno == null)
                return EstadoRecurso.NoEncontrado;

            return entorno.UsuarioId == usuarioId ? entorno : EstadoRecurso.Ajeno;
        }

        private static EntornoPersonalResponseDto Mapear(EntornoPersonal entorno) => new()
        {
            EntornoId = entorno.EntornoId,
            UsuarioId = entorno.UsuarioId,
            ModuloClave = entorno.ModuloClave,
            Titulo = entorno.Titulo,
            Subtitulo = entorno.Subtitulo,
            ValorPrincipal = entorno.ValorPrincipal,
            Etiqueta = entorno.Etiqueta,
            DatosJson = entorno.DatosJson,
            FechaCreacion = entorno.FechaCreacion,
            FechaActualizacion = entorno.FechaActualizacion
        };
    }
}

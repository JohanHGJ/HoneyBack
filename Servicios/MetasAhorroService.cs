using HoneyBack.DTOs;
using HoneyBack.Models;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Servicios
{
    public class MetasAhorroService : IMetasAhorroService
    {
        private readonly HoneyBalanceDbContext _context;

        public MetasAhorroService(HoneyBalanceDbContext context)
        {
            _context = context;
        }

        public Task<List<MetaAhorroResponseDto>> ObtenerPorUsuarioAsync(int usuarioId) =>
            ListarAsync(PorPrioridad(_context.MetasAhorros.Where(m => m.UsuarioId == usuarioId)));

        public Task<PaginaDto<MetaAhorroResponseDto>> ObtenerPaginaAsync(int usuarioId, int pagina, int? tamano) =>
            PorPrioridad(_context.MetasAhorros.Where(m => m.UsuarioId == usuarioId))
                .ThenBy(m => m.MetaId)
                .PaginarAsync(pagina, tamano, Mapear);

        public async Task<Resultado<MetaAhorroResponseDto>> ObtenerPorIdAsync(int usuarioId, int id) =>
            (await BuscarAsync(usuarioId, id)).Convertir(Mapear);

        public Task<List<MetaAhorroResponseDto>> ObtenerActivasPorUsuarioAsync(int usuarioId) =>
            ListarAsync(PorPrioridad(_context.MetasAhorros
                .Where(m => m.UsuarioId == usuarioId && m.Activa == true && m.Completada == false)));

        public Task<List<MetaAhorroResponseDto>> ObtenerCompletadasPorUsuarioAsync(int usuarioId) =>
            ListarAsync(_context.MetasAhorros
                .Where(m => m.UsuarioId == usuarioId && m.Completada == true)
                .OrderByDescending(m => m.FechaCompletada));

        public async Task<MetaAhorroResponseDto> CrearAsync(int usuarioId, MetaAhorroCreateDto dto)
        {
            var meta = new MetasAhorro
            {
                UsuarioId = usuarioId,
                Nombre = dto.Nombre,
                Descripcion = dto.Descripcion,
                Categoria = dto.Categoria ?? "otro",
                MontoObjetivo = dto.MontoObjetivo,
                MontoActual = dto.MontoActual ?? 0,
                FechaInicio = DateOnly.FromDateTime(DateTime.UtcNow),
                FechaObjetivo = dto.FechaObjetivo,
                Color = dto.Color ?? "#FFD8A9",
                Icono = dto.Icono,
                Prioridad = dto.Prioridad ?? 0,
                Activa = true,
                Completada = false
            };

            _context.MetasAhorros.Add(meta);
            await _context.SaveChangesAsync();
            return Mapear(meta);
        }

        public async Task<Resultado<MetaAhorroResponseDto>> ActualizarAsync(int usuarioId, int id, MetaAhorroUpdateDto dto)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } meta)
                return busqueda.Estado;

            meta.Nombre = dto.Nombre;
            meta.Descripcion = dto.Descripcion;
            meta.MontoObjetivo = dto.MontoObjetivo;
            meta.MontoActual = dto.MontoActual;
            meta.FechaObjetivo = dto.FechaObjetivo;
            meta.Color = dto.Color;
            meta.Icono = dto.Icono;
            meta.Prioridad = dto.Prioridad;
            meta.Activa = dto.Activa;
            meta.Completada = dto.Completada;
            CompletarSiAlcanzoElObjetivo(meta);

            await _context.SaveChangesAsync();
            return Mapear(meta);
        }

        public async Task<Resultado<MetaAhorroResponseDto>> ActualizarMontoAsync(int usuarioId, int id, decimal nuevoMonto)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } meta)
                return busqueda.Estado;

            meta.MontoActual = nuevoMonto;
            CompletarSiAlcanzoElObjetivo(meta);

            await _context.SaveChangesAsync();
            return Mapear(meta);
        }

        public async Task<EstadoRecurso> MarcarComoCompletadaAsync(int usuarioId, int id)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } meta)
                return busqueda.Estado;

            meta.Completada = true;
            meta.FechaCompletada = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
            await _context.SaveChangesAsync();
            return EstadoRecurso.Correcto;
        }

        public async Task<EstadoRecurso> EliminarAsync(int usuarioId, int id)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } meta)
                return busqueda.Estado;

            _context.MetasAhorros.Remove(meta);
            await _context.SaveChangesAsync();
            return EstadoRecurso.Correcto;
        }

        private static IOrderedQueryable<MetasAhorro> PorPrioridad(IQueryable<MetasAhorro> consulta) =>
            consulta.OrderByDescending(m => m.Prioridad).ThenBy(m => m.FechaObjetivo);

        private static async Task<List<MetaAhorroResponseDto>> ListarAsync(IQueryable<MetasAhorro> consulta) =>
            (await consulta.ToListAsync()).Select(Mapear).ToList();

        private async Task<Resultado<MetasAhorro>> BuscarAsync(int usuarioId, int id)
        {
            var meta = await _context.MetasAhorros.FindAsync(id);
            if (meta == null)
                return EstadoRecurso.NoEncontrado;

            return meta.UsuarioId == usuarioId ? meta : EstadoRecurso.Ajeno;
        }

        private static void CompletarSiAlcanzoElObjetivo(MetasAhorro meta)
        {
            if (meta.MontoActual >= meta.MontoObjetivo && meta.Completada == false)
            {
                meta.Completada = true;
                meta.FechaCompletada = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
            }
        }

        private static MetaAhorroResponseDto Mapear(MetasAhorro meta) => new()
        {
            MetaId = meta.MetaId,
            UsuarioId = meta.UsuarioId,
            Nombre = meta.Nombre,
            Descripcion = meta.Descripcion,
            Categoria = meta.Categoria ?? "otro",
            MontoObjetivo = meta.MontoObjetivo,
            MontoActual = meta.MontoActual ?? 0,
            FechaInicio = meta.FechaInicio,
            FechaObjetivo = meta.FechaObjetivo,
            FechaCompletada = meta.FechaCompletada,
            Color = meta.Color,
            Icono = meta.Icono,
            Prioridad = meta.Prioridad,
            Activa = meta.Activa,
            Completada = meta.Completada
        };
    }
}

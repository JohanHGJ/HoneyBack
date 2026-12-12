using HoneyBack.DTOs;
using HoneyBack.Models;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Servicios
{
    public class TransaccionesService : ITransaccionesService
    {
        private readonly HoneyBalanceDbContext _context;

        public TransaccionesService(HoneyBalanceDbContext context)
        {
            _context = context;
        }

        public Task<List<TransaccionResponseDto>> ObtenerPorUsuarioAsync(int usuarioId) =>
            ListarAsync(DelUsuario(usuarioId));

        public Task<PaginaDto<TransaccionResponseDto>> ObtenerPaginaAsync(int usuarioId, int pagina, int? tamano) =>
            Ordenar(DelUsuario(usuarioId))
                .ThenByDescending(t => t.TransaccionId)
                .PaginarAsync(pagina, tamano, Mapear);

        public async Task<Resultado<TransaccionResponseDto>> ObtenerPorIdAsync(int usuarioId, int id) =>
            (await BuscarAsync(usuarioId, id)).Convertir(Mapear);

        public Task<List<TransaccionResponseDto>> ObtenerPorUsuarioYFechaAsync(int usuarioId, DateOnly fechaInicio, DateOnly fechaFin) =>
            ListarAsync(DelUsuario(usuarioId).Where(t => t.Fecha >= fechaInicio && t.Fecha <= fechaFin));

        public Task<List<TransaccionResponseDto>> ObtenerPorUsuarioYTipoAsync(int usuarioId, TipoTransaccion tipo) =>
            ListarAsync(DelUsuario(usuarioId).Where(t => t.Tipo == tipo));

        public Task<List<TransaccionResponseDto>> ObtenerPorUsuarioYCategoriaAsync(int usuarioId, string categoria) =>
            ListarAsync(DelUsuario(usuarioId).Where(t => t.Categoria != null && t.Categoria.ToLower() == categoria.ToLower()));

        public async Task<TransaccionResponseDto> CrearAsync(int usuarioId, TransaccionCreateDto dto)
        {
            var transaccion = new Transaccion
            {
                UsuarioId = usuarioId,
                Nombre = dto.Nombre,
                Monto = dto.Monto,
                Tipo = LeerTipo(dto.Tipo),
                Fecha = dto.Fecha,
                Categoria = dto.Categoria,
                FechaCreacion = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified)
            };

            _context.Transacciones.Add(transaccion);
            await _context.SaveChangesAsync();
            return Mapear(transaccion);
        }

        public async Task<Resultado<TransaccionResponseDto>> ActualizarAsync(int usuarioId, int id, TransaccionUpdateDto dto)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } transaccion)
                return busqueda.Estado;

            transaccion.Nombre = dto.Nombre ?? transaccion.Nombre;
            transaccion.Monto = dto.Monto ?? transaccion.Monto;
            if (!string.IsNullOrEmpty(dto.Tipo))
                transaccion.Tipo = LeerTipo(dto.Tipo);
            transaccion.Fecha = dto.Fecha ?? transaccion.Fecha;
            transaccion.Categoria = dto.Categoria ?? transaccion.Categoria;

            await _context.SaveChangesAsync();
            return Mapear(transaccion);
        }

        public async Task<EstadoRecurso> EliminarAsync(int usuarioId, int id)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } transaccion)
                return busqueda.Estado;

            _context.Transacciones.Remove(transaccion);
            await _context.SaveChangesAsync();
            return EstadoRecurso.Correcto;
        }

        public async Task<decimal> ObtenerTotalAsync(int usuarioId, TipoTransaccion tipo, int anio, int mes)
        {
            var fechaInicio = new DateOnly(anio, mes, 1);
            var fechaFin = fechaInicio.AddMonths(1).AddDays(-1);

            return await DelUsuario(usuarioId)
                .Where(t => t.Tipo == tipo && t.Fecha >= fechaInicio && t.Fecha <= fechaFin)
                .SumAsync(t => t.Monto);
        }

        private IQueryable<Transaccion> DelUsuario(int usuarioId) =>
            _context.Transacciones.Where(t => t.UsuarioId == usuarioId);

        private static IOrderedQueryable<Transaccion> Ordenar(IQueryable<Transaccion> consulta) =>
            consulta.OrderByDescending(t => t.Fecha).ThenByDescending(t => t.FechaCreacion);

        private static async Task<List<TransaccionResponseDto>> ListarAsync(IQueryable<Transaccion> consulta) =>
            (await Ordenar(consulta).ToListAsync()).Select(Mapear).ToList();

        private async Task<Resultado<Transaccion>> BuscarAsync(int usuarioId, int id)
        {
            var transaccion = await _context.Transacciones.FindAsync(id);
            if (transaccion == null)
                return EstadoRecurso.NoEncontrado;

            return transaccion.UsuarioId == usuarioId ? transaccion : EstadoRecurso.Ajeno;
        }

        private static TipoTransaccion LeerTipo(string texto) =>
            TipoTransaccionTexto.Leer(texto) ?? throw new ReglaNegocioException("Tipo debe ser 'ingreso' o 'gasto'");

        private static TransaccionResponseDto Mapear(Transaccion transaccion) => new()
        {
            TransaccionId = transaccion.TransaccionId,
            UsuarioId = transaccion.UsuarioId,
            Nombre = transaccion.Nombre,
            Monto = transaccion.Monto,
            Tipo = transaccion.Tipo.ATexto(),
            Fecha = transaccion.Fecha.ToString("yyyy-MM-dd"),
            Categoria = transaccion.Categoria,
            FechaCreacion = transaccion.FechaCreacion
        };
    }
}

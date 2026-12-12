using HoneyBack.DTOs;
using HoneyBack.Models;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Servicios
{
    public class SesionesService : ISesionesService
    {
        private readonly HoneyBalanceDbContext _context;

        public SesionesService(HoneyBalanceDbContext context)
        {
            _context = context;
        }

        public async Task<List<SesionResponseDto>> ObtenerPorUsuarioAsync(int usuarioId)
        {
            var sesiones = await _context.Sesiones
                .AsNoTracking()
                .Where(s => s.UsuarioId == usuarioId)
                .OrderByDescending(s => s.FechaCreacion)
                .Take(50)
                .ToListAsync();
            return sesiones.Select(Mapear).ToList();
        }

        public async Task<Resultado<SesionResponseDto>> ObtenerPorIdAsync(int usuarioId, long id) =>
            (await BuscarAsync(usuarioId, id)).Convertir(Mapear);

        public async Task<SesionResponseDto> CrearAsync(int usuarioId, SesionCreateDto dto, string? ip, string? userAgent)
        {
            var sesion = new Sesion
            {
                UsuarioId = usuarioId,
                TokenSesion = dto.TokenSesion,
                FechaExpiracion = DateTime.SpecifyKind(dto.FechaExpiracion, DateTimeKind.Unspecified),
                FechaCreacion = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified),
                Ipaddress = ip,
                UserAgent = userAgent
            };

            _context.Sesiones.Add(sesion);
            await _context.SaveChangesAsync();
            return Mapear(sesion);
        }

        public async Task<EstadoRecurso> EliminarAsync(int usuarioId, long id)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } sesion)
                return busqueda.Estado;

            _context.Sesiones.Remove(sesion);
            await _context.SaveChangesAsync();
            return EstadoRecurso.Correcto;
        }

        public async Task<bool> ValidarTokenAsync(string token)
        {
            var ahora = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
            var sesion = await _context.Sesiones.FirstOrDefaultAsync(s => s.TokenSesion == token);
            return sesion != null && sesion.FechaExpiracion > ahora;
        }

        public async Task LimpiarSesionesExpiradasAsync()
        {
            var ahora = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
            var limite90 = ahora.AddDays(-90);

            // Soft-delete: sesiones recientes expiradas → marcar Activa=false para analytics
            var recientes = await _context.Sesiones
                .Where(s => s.FechaExpiracion < ahora && s.Activa != false && s.FechaCreacion != null)
                .ToListAsync();
            foreach (var s in recientes)
                s.Activa = false;

            // Hard-delete: sesiones muy antiguas (>90 días) o sin FechaCreacion (legacy)
            var antiguas = await _context.Sesiones
                .Where(s => s.FechaCreacion == null || s.FechaCreacion < limite90)
                .ToListAsync();
            _context.Sesiones.RemoveRange(antiguas);

            await _context.SaveChangesAsync();
        }

        private async Task<Resultado<Sesion>> BuscarAsync(int usuarioId, long id)
        {
            var sesion = await _context.Sesiones.FindAsync(id);
            if (sesion == null)
                return EstadoRecurso.NoEncontrado;

            return sesion.UsuarioId == usuarioId ? sesion : EstadoRecurso.Ajeno;
        }

        private static SesionResponseDto Mapear(Sesion sesion) => new()
        {
            SesionId = sesion.SesionId,
            UsuarioId = sesion.UsuarioId,
            FechaExpiracion = sesion.FechaExpiracion,
            FechaCreacion = sesion.FechaCreacion,
            Ipaddress = sesion.Ipaddress,
            UserAgent = sesion.UserAgent,
            Activa = sesion.Activa
        };
    }
}

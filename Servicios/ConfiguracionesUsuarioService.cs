using HoneyBack.DTOs;
using HoneyBack.Models;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Servicios
{
    public class ConfiguracionesUsuarioService : IConfiguracionesUsuarioService
    {
        private readonly HoneyBalanceDbContext _context;

        public ConfiguracionesUsuarioService(HoneyBalanceDbContext context)
        {
            _context = context;
        }

        public async Task<ConfiguracionUsuarioResponseDto?> ObtenerPorUsuarioIdAsync(int usuarioId)
        {
            var configuracion = await DelUsuarioAsync(usuarioId);
            return configuracion == null ? null : Mapear(configuracion);
        }

        public async Task<Resultado<ConfiguracionUsuarioResponseDto>> ObtenerPorIdAsync(int usuarioId, int id) =>
            (await BuscarAsync(usuarioId, id)).Convertir(Mapear);

        public async Task<Resultado<ConfiguracionUsuarioResponseDto>> CrearAsync(int usuarioId, ConfiguracionUsuarioCreateDto dto)
        {
            if (await DelUsuarioAsync(usuarioId) != null)
                return EstadoRecurso.Conflicto;

            var ahora = Ahora();
            var configuracion = new ConfiguracionesUsuario
            {
                UsuarioId = usuarioId,
                NotificacionesEmail = dto.NotificacionesEmail ?? true,
                NotificacionesPush = dto.NotificacionesPush ?? true,
                Tema = dto.Tema ?? "dark",
                Idioma = dto.Idioma ?? "es",
                Timezone = dto.Timezone ?? "America/Bogota",
                FormatoFecha = dto.FormatoFecha ?? "DD/MM/YYYY",
                PrimeraVez = dto.PrimeraVez ?? true,
                MonedaPreferida = dto.MonedaPreferida ?? "COP",
                NombreUsuario = dto.NombreUsuario,
                AvatarUrl = dto.AvatarUrl,
                EsVeterano = false,
                FechaCreacion = ahora,
                FechaActualizacion = ahora
            };

            _context.ConfiguracionesUsuarios.Add(configuracion);
            await _context.SaveChangesAsync();
            return Mapear(configuracion);
        }

        public async Task<Resultado<ConfiguracionUsuarioResponseDto>> ActualizarAsync(int usuarioId, int id, ConfiguracionUsuarioUpdateDto dto)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } configuracion)
                return busqueda.Estado;

            configuracion.NotificacionesEmail = dto.NotificacionesEmail ?? configuracion.NotificacionesEmail;
            configuracion.NotificacionesPush = dto.NotificacionesPush ?? configuracion.NotificacionesPush;
            configuracion.Tema = dto.Tema ?? configuracion.Tema;
            configuracion.Idioma = dto.Idioma ?? configuracion.Idioma;
            configuracion.Timezone = dto.Timezone ?? configuracion.Timezone;
            configuracion.FormatoFecha = dto.FormatoFecha ?? configuracion.FormatoFecha;
            configuracion.PrimeraVez = dto.PrimeraVez ?? configuracion.PrimeraVez;
            configuracion.ConfiguracionPersonalizada = dto.ConfiguracionPersonalizada ?? configuracion.ConfiguracionPersonalizada;
            configuracion.MonedaPreferida = dto.MonedaPreferida ?? configuracion.MonedaPreferida;
            configuracion.NombreUsuario = dto.NombreUsuario ?? configuracion.NombreUsuario;
            configuracion.AvatarUrl = dto.AvatarUrl ?? configuracion.AvatarUrl;
            configuracion.FechaActualizacion = Ahora();

            await _context.SaveChangesAsync();
            return Mapear(configuracion);
        }

        public async Task<EstadoRecurso> EliminarAsync(int usuarioId, int id)
        {
            var busqueda = await BuscarAsync(usuarioId, id);
            if (busqueda.Valor is not { } configuracion)
                return busqueda.Estado;

            _context.ConfiguracionesUsuarios.Remove(configuracion);
            await _context.SaveChangesAsync();
            return EstadoRecurso.Correcto;
        }

        public async Task<bool> MarcarComoVeterano(int usuarioId)
        {
            var configuracion = await DelUsuarioAsync(usuarioId);
            if (configuracion == null)
                return false;

            configuracion.PrimeraVez = false;
            configuracion.EsVeterano = true;
            configuracion.FechaActualizacion = Ahora();
            await _context.SaveChangesAsync();
            return true;
        }

        private static DateTime Ahora() => DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);

        private Task<ConfiguracionesUsuario?> DelUsuarioAsync(int usuarioId) =>
            _context.ConfiguracionesUsuarios.FirstOrDefaultAsync(c => c.UsuarioId == usuarioId);

        private async Task<Resultado<ConfiguracionesUsuario>> BuscarAsync(int usuarioId, int id)
        {
            var configuracion = await _context.ConfiguracionesUsuarios.FindAsync(id);
            if (configuracion == null)
                return EstadoRecurso.NoEncontrado;

            return configuracion.UsuarioId == usuarioId ? configuracion : EstadoRecurso.Ajeno;
        }

        private static ConfiguracionUsuarioResponseDto Mapear(ConfiguracionesUsuario configuracion) => new()
        {
            ConfiguracionId = configuracion.ConfiguracionId,
            UsuarioId = configuracion.UsuarioId,
            NotificacionesEmail = configuracion.NotificacionesEmail ?? true,
            NotificacionesPush = configuracion.NotificacionesPush ?? true,
            Tema = configuracion.Tema ?? "dark",
            Idioma = configuracion.Idioma ?? "es",
            Timezone = configuracion.Timezone ?? "America/Bogota",
            FormatoFecha = configuracion.FormatoFecha ?? "DD/MM/YYYY",
            PrimeraVez = configuracion.PrimeraVez ?? true,
            ConfiguracionPersonalizada = configuracion.ConfiguracionPersonalizada,
            FechaActualizacion = configuracion.FechaActualizacion ?? Ahora(),
            FechaCreacion = configuracion.FechaCreacion,
            MonedaPreferida = configuracion.MonedaPreferida ?? "COP",
            NombreUsuario = configuracion.NombreUsuario,
            AvatarUrl = configuracion.AvatarUrl,
            EsVeterano = configuracion.EsVeterano ?? false
        };
    }
}

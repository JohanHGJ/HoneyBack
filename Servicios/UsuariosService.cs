using HoneyBack.DTOs;
using HoneyBack.Models;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Servicios
{
    public class UsuariosService : IUsuariosService
    {
        private readonly HoneyBalanceDbContext _context;

        public UsuariosService(HoneyBalanceDbContext context)
        {
            _context = context;
        }

        public async Task<UsuarioResponseDto?> ObtenerPorIdAsync(int id)
        {
            var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.UsuarioId == id);
            return usuario == null ? null : Mapear(usuario);
        }

        public async Task<Resultado<UsuarioResponseDto>> ObtenerPorEmailAsync(int usuarioId, string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return EstadoRecurso.NoEncontrado;

            var normalizedEmail = email.Trim().ToLower();
            var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);
            if (usuario == null)
                return EstadoRecurso.NoEncontrado;

            return usuario.UsuarioId == usuarioId ? Mapear(usuario) : EstadoRecurso.Ajeno;
        }

        public async Task<Resultado<UsuarioResponseDto>> ActualizarAsync(int id, UsuarioUpdateDto dto)
        {
            var usuario = await _context.Usuarios.FindAsync(id);
            if (usuario == null)
                return EstadoRecurso.NoEncontrado;

            if (!string.Equals(usuario.Email, dto.Email, StringComparison.OrdinalIgnoreCase) && await ExisteEmailAsync(dto.Email))
                return EstadoRecurso.Conflicto;

            usuario.NombreCompleto = dto.NombreCompleto;
            usuario.Email = dto.Email.Trim().ToLower();

            await _context.SaveChangesAsync();
            return Mapear(usuario);
        }

        public async Task<bool> EliminarCuentaAsync(int id)
        {
            // Con EnableRetryOnFailure, una transacción manual debe ejecutarse dentro de la estrategia de reintento.
            var estrategia = _context.Database.CreateExecutionStrategy();
            return await estrategia.ExecuteAsync(async () =>
            {
                await using var transaccion = await _context.Database.BeginTransactionAsync();

                if (!await _context.Usuarios.AnyAsync(u => u.UsuarioId == id))
                    return false;

                await _context.Transacciones.Where(t => t.UsuarioId == id).ExecuteDeleteAsync();
                await _context.MetasAhorros.Where(m => m.UsuarioId == id).ExecuteDeleteAsync();
                await _context.EntornosPersonales.Where(e => e.UsuarioId == id).ExecuteDeleteAsync();
                await _context.EmpresaFacturas.Where(f => f.UsuarioId == id).ExecuteDeleteAsync();
                await _context.EmpresaIngresos.Where(i => i.UsuarioId == id).ExecuteDeleteAsync();
                await _context.EmpresaGastos.Where(g => g.UsuarioId == id).ExecuteDeleteAsync();
                await _context.EmpresaCuentas.Where(c => c.UsuarioId == id).ExecuteDeleteAsync();
                await _context.EmpresaConfiguraciones.Where(c => c.UsuarioId == id).ExecuteDeleteAsync();
                await _context.ConfiguracionesUsuarios.Where(c => c.UsuarioId == id).ExecuteDeleteAsync();
                await _context.OnboardingUsuarios.Where(o => o.UsuarioId == id).ExecuteDeleteAsync();
                await _context.Sesiones.Where(s => s.UsuarioId == id).ExecuteDeleteAsync();
                await _context.RefreshTokens.Where(r => r.UsuarioId == id).ExecuteDeleteAsync();
                await _context.PasswordResetTokens.Where(p => p.UsuarioId == id).ExecuteDeleteAsync();
                await _context.RegistrosLogin.Where(r => r.UsuarioId == id).ExecuteDeleteAsync();
                await _context.MensajesContactos
                    .Where(m => m.UsuarioId == id)
                    .ExecuteUpdateAsync(set => set.SetProperty(m => m.UsuarioId, (int?)null));
                await _context.Usuarios.Where(u => u.UsuarioId == id).ExecuteDeleteAsync();

                await transaccion.CommitAsync();
                return true;
            });
        }

        private async Task<bool> ExisteEmailAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return false;

            var normalizedEmail = email.Trim().ToLower();
            return await _context.Usuarios.AnyAsync(u => u.Email.ToLower() == normalizedEmail);
        }

        private static UsuarioResponseDto Mapear(Usuario usuario) => new()
        {
            UsuarioId = usuario.UsuarioId,
            NombreCompleto = usuario.NombreCompleto,
            Email = usuario.Email,
            FechaRegistro = usuario.FechaRegistro
        };
    }
}

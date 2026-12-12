using HoneyBack.DTOs.Auth;

namespace HoneyBack.Servicios
{
    public enum ErrorAuth
    {
        DatosInvalidos,
        NoAutorizado,
        NoEncontrado,
        Conflicto,
        ServicioNoDisponible
    }

    /// <summary>Rechazo de una operación de autenticación. El mensaje puede mostrarse al usuario.</summary>
    public record FalloAuth(ErrorAuth Error, string Mensaje);

    public readonly record struct ResultadoAuth<T>(T? Valor, FalloAuth? Fallo)
    {
        public static implicit operator ResultadoAuth<T>(T valor) => new(valor, null);
        public static implicit operator ResultadoAuth<T>(FalloAuth fallo) => new(default, fallo);
    }

    /// <summary>Las operaciones que devuelven FalloAuth? devuelven null cuando se completan.</summary>
    public interface IAuthService
    {
        Task<ResultadoAuth<LoginResponseDto>> LoginAsync(LoginRequestDto request, string ip, string? userAgent);
        Task<ResultadoAuth<LoginResponseDto>> LoginConGoogleAsync(string idToken, string ip, string? userAgent);
        Task<ResultadoAuth<RegisterResponseDto>> RegistrarAsync(RegisterRequestDto request, string ip);
        Task<ResultadoAuth<UsuarioDto>> ObtenerUsuarioAsync(int usuarioId);
        Task<FalloAuth?> EliminarCuentaAsync(int usuarioId, string? password);
        Task<FalloAuth?> CambiarPasswordAsync(int usuarioId, CambiarPasswordDto request);
        Task CerrarSesionAsync(int? usuarioId, string token, string ip);
        Task<ResultadoAuth<RefreshTokenResponseDto>> RenovarTokenAsync(string refreshToken, string ip);
        Task SolicitarRecuperacionAsync(string email, string ip);
        Task<FalloAuth?> RestablecerPasswordAsync(ResetPasswordRequestDto request);
    }
}

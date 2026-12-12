using System.Security.Cryptography;
using Google.Apis.Auth;
using HoneyBack.DTOs.Auth;
using HoneyBack.Models;
using Microsoft.EntityFrameworkCore;

namespace HoneyBack.Servicios
{
    public class AuthService : IAuthService
    {
        private const int TokenExpirationMinutes = 15;
        private const string SpecialChars = "!@#$%^&*()_+-=[]{}|;':\",./<>?";
        private const string MarcadorCuentaGoogle = "GOOGLE_OAUTH";

        private readonly HoneyBalanceDbContext _context;
        private readonly IUsuariosService _usuariosService;
        private readonly ISesionesService _sesionesService;
        private readonly IJwtTokenService _jwtTokenService;
        private readonly IEmailService _emailService;
        private readonly IRecaptchaService _recaptchaService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AuthService> _logger;

        public AuthService(
            HoneyBalanceDbContext context,
            IUsuariosService usuariosService,
            ISesionesService sesionesService,
            IJwtTokenService jwtTokenService,
            IEmailService emailService,
            IRecaptchaService recaptchaService,
            IConfiguration configuration,
            ILogger<AuthService> logger)
        {
            _context = context;
            _usuariosService = usuariosService;
            _sesionesService = sesionesService;
            _jwtTokenService = jwtTokenService;
            _emailService = emailService;
            _recaptchaService = recaptchaService;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<ResultadoAuth<LoginResponseDto>> LoginAsync(LoginRequestDto request, string ip, string? userAgent)
        {
            var usuario = await UsuarioPorEmailAsync(request.Email);
            if (usuario == null)
            {
                _logger.LogWarning("Login fallido: email no encontrado ip={IP}", ip);
                return new FalloAuth(ErrorAuth.NoAutorizado, "Credenciales inválidas");
            }

            if (!TienePassword(usuario))
            {
                _logger.LogWarning("Login con contraseña en cuenta sin hash BCrypt: usuarioId={UserId} ip={IP}", usuario.UsuarioId, ip);
                return new FalloAuth(ErrorAuth.NoAutorizado, usuario.PasswordHash == MarcadorCuentaGoogle
                    ? "Esta cuenta inicia sesión con Google"
                    : "Credenciales inválidas");
            }

            // El marcador de cuentas de Google nunca es una contraseña válida, aunque alguna cuenta tenga su hash BCrypt.
            var passwordValida = request.Password != MarcadorCuentaGoogle
                && BCrypt.Net.BCrypt.Verify(request.Password, usuario.PasswordHash);

            if (!passwordValida)
            {
                _logger.LogWarning("Login fallido: contraseña inválida usuarioId={UserId} ip={IP}", usuario.UsuarioId, ip);
                return new FalloAuth(ErrorAuth.NoAutorizado, "Credenciales inválidas");
            }

            var respuesta = await IniciarSesionAsync(usuario, ip, userAgent);
            _logger.LogInformation("Login exitoso: usuarioId={UserId} ip={IP}", usuario.UsuarioId, ip);
            return respuesta;
        }

        public async Task<ResultadoAuth<LoginResponseDto>> LoginConGoogleAsync(string idToken, string ip, string? userAgent)
        {
            try
            {
                var clientId = _configuration["Google:ClientId"]
                    ?? throw new InvalidOperationException("Google:ClientId no configurado");

                var settings = new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { clientId }
                };

                var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);

                // Sin correo verificado, un token de Google podría tomar una cuenta registrada con ese correo.
                if (!payload.EmailVerified)
                {
                    _logger.LogWarning("Google login rechazado: correo no verificado ip={IP}", ip);
                    return new FalloAuth(ErrorAuth.NoAutorizado, "Tu correo de Google no está verificado");
                }

                var usuario = await UsuarioPorEmailAsync(payload.Email);
                if (usuario == null)
                {
                    usuario = await CrearUsuarioAsync(new Usuario
                    {
                        NombreCompleto = payload.Name ?? payload.Email,
                        Email = payload.Email.ToLower().Trim(),
                        PasswordHash = MarcadorCuentaGoogle,
                        AvatarUrl = payload.Picture,
                        Activo = true
                    });
                    _logger.LogInformation("Usuario creado via Google OAuth: usuarioId={UserId} ip={IP}", usuario.UsuarioId, ip);
                }

                var respuesta = await IniciarSesionAsync(usuario, ip, userAgent);
                _logger.LogInformation("Google login exitoso: usuarioId={UserId} ip={IP}", usuario.UsuarioId, ip);
                return respuesta;
            }
            catch (InvalidJwtException ex)
            {
                _logger.LogWarning("Token de Google inválido: {Msg} ip={IP}", ex.Message, ip);
                return new FalloAuth(ErrorAuth.NoAutorizado, "Token de Google inválido o expirado");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("Google:ClientId"))
            {
                _logger.LogError("Google:ClientId no configurado correctamente en el servidor");
                return new FalloAuth(ErrorAuth.ServicioNoDisponible, "El servicio de autenticación con Google no está disponible temporalmente");
            }
        }

        public async Task<ResultadoAuth<RegisterResponseDto>> RegistrarAsync(RegisterRequestDto request, string ip)
        {
            if (!await _recaptchaService.ValidarTokenAsync(request.RecaptchaToken))
            {
                _logger.LogWarning("Registro rechazado: reCAPTCHA inválido ip={IP}", ip);
                return new FalloAuth(ErrorAuth.DatosInvalidos, "Verificación reCAPTCHA fallida. Intenta de nuevo.");
            }

            if (!IsValidEmail(request.Email))
                return new FalloAuth(ErrorAuth.DatosInvalidos, "El formato del email no es válido");

            var emailNormalizado = request.Email.Trim().ToLower();
            if (await _context.Usuarios.AnyAsync(u => u.Email.ToLower() == emailNormalizado))
                return new FalloAuth(ErrorAuth.Conflicto, "El email ya está registrado");

            if (!EsPasswordSeguro(request.Password, out var razon))
                return new FalloAuth(ErrorAuth.DatosInvalidos, razon);

            var usuario = await CrearUsuarioAsync(new Usuario
            {
                NombreCompleto = request.NombreCompleto,
                Email = request.Email.ToLower().Trim(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password)
            });
            _logger.LogInformation("Registro exitoso: usuarioId={UserId} ip={IP}", usuario.UsuarioId, ip);

            return new RegisterResponseDto
            {
                UsuarioId = usuario.UsuarioId,
                NombreCompleto = usuario.NombreCompleto,
                Email = usuario.Email,
                FechaRegistro = usuario.FechaRegistro
            };
        }

        public async Task<ResultadoAuth<UsuarioDto>> ObtenerUsuarioAsync(int usuarioId)
        {
            var usuario = await UsuarioPorIdAsync(usuarioId);
            if (usuario == null)
                return UsuarioNoEncontrado;

            return Mapear(usuario);
        }

        public async Task<FalloAuth?> EliminarCuentaAsync(int usuarioId, string? password)
        {
            var usuario = await UsuarioPorIdAsync(usuarioId);
            if (usuario == null)
                return UsuarioNoEncontrado;

            if (TienePassword(usuario) &&
                (string.IsNullOrEmpty(password) || !BCrypt.Net.BCrypt.Verify(password, usuario.PasswordHash)))
            {
                _logger.LogWarning("Eliminación de cuenta rechazada: contraseña incorrecta. usuarioId={UserId}", usuarioId);
                return new FalloAuth(ErrorAuth.DatosInvalidos, "La contraseña es incorrecta");
            }

            await _usuariosService.EliminarCuentaAsync(usuarioId);
            _logger.LogInformation("Cuenta eliminada: usuarioId={UserId}", usuarioId);
            return null;
        }

        public async Task<FalloAuth?> CambiarPasswordAsync(int usuarioId, CambiarPasswordDto request)
        {
            if (request.PasswordNueva != request.ConfirmarPasswordNueva)
                return new FalloAuth(ErrorAuth.DatosInvalidos, "La nueva contraseña y su confirmación no coinciden");

            if (!EsPasswordSeguro(request.PasswordNueva, out var razon))
                return new FalloAuth(ErrorAuth.DatosInvalidos, razon);

            var usuario = await UsuarioPorIdAsync(usuarioId);
            if (usuario == null)
                return UsuarioNoEncontrado;

            if (!TienePassword(usuario))
                return new FalloAuth(ErrorAuth.DatosInvalidos, "Tu cuenta inicia sesión con Google y no tiene contraseña");

            if (!BCrypt.Net.BCrypt.Verify(request.PasswordActual, usuario.PasswordHash))
            {
                _logger.LogWarning("Cambio de contraseña fallido: contraseña actual incorrecta. usuarioId={UserId}", usuarioId);
                return new FalloAuth(ErrorAuth.DatosInvalidos, "La contraseña actual es incorrecta");
            }

            if (BCrypt.Net.BCrypt.Verify(request.PasswordNueva, usuario.PasswordHash))
                return new FalloAuth(ErrorAuth.DatosInvalidos, "La nueva contraseña no puede ser igual a la actual");

            usuario.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.PasswordNueva);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Contraseña cambiada: usuarioId={UserId}", usuarioId);
            return null;
        }

        public async Task CerrarSesionAsync(int? usuarioId, string token, string ip)
        {
            var sesion = await _context.Sesiones.FirstOrDefaultAsync(s => s.TokenSesion == token);
            if (sesion != null)
            {
                sesion.Activa = false;
                await _context.SaveChangesAsync();
            }

            _logger.LogInformation("Logout: usuarioId={UserId} ip={IP}", usuarioId, ip);
        }

        public async Task<ResultadoAuth<RefreshTokenResponseDto>> RenovarTokenAsync(string refreshToken, string ip)
        {
            var stored = await _context.RefreshTokens
                .Include(r => r.Usuario)
                .FirstOrDefaultAsync(r => r.Token == refreshToken && !r.IsRevoked);

            if (stored == null || stored.ExpiresAt < DateTime.UtcNow)
            {
                _logger.LogWarning("Refresh token inválido o expirado. ip={IP}", ip);
                return new FalloAuth(ErrorAuth.NoAutorizado, "Refresh token inválido o expirado.");
            }

            var nuevoRefreshToken = GenerarRefreshToken();
            stored.IsRevoked = true;
            stored.ReplacedByToken = nuevoRefreshToken;

            var (accessToken, expiresAt) = _jwtTokenService.Generate(stored.Usuario);

            _context.RefreshTokens.Add(NuevoRefreshToken(stored.UsuarioId, nuevoRefreshToken));
            await _context.SaveChangesAsync();

            return new RefreshTokenResponseDto
            {
                AccessToken = accessToken,
                ExpiresAt = expiresAt.ToString("o"),
                RefreshToken = nuevoRefreshToken
            };
        }

        public async Task SolicitarRecuperacionAsync(string email, string ip)
        {
            var usuario = await UsuarioPorEmailAsync(email);
            if (usuario == null)
            {
                _logger.LogInformation("Recuperación solicitada para email no registrado: ip={IP}", ip);
                return;
            }

            var tokensAnteriores = await _context.PasswordResetTokens
                .Where(t => t.UsuarioId == usuario.UsuarioId && !t.Used)
                .ToListAsync();

            foreach (var tokenAnterior in tokensAnteriores)
                tokenAnterior.Used = true;

            var token = GenerateSecureToken();
            var now = Ahora();

            _context.PasswordResetTokens.Add(new PasswordResetToken
            {
                UsuarioId = usuario.UsuarioId,
                Token = token,
                CreatedAtUtc = now,
                ExpiresAtUtc = now.AddMinutes(TokenExpirationMinutes),
                Used = false
            });
            await _context.SaveChangesAsync();

            var emailSent = await _emailService.SendPasswordResetEmailAsync(
                usuario.Email,
                usuario.NombreCompleto ?? usuario.Email,
                token);

            if (emailSent)
                _logger.LogInformation("Código de recuperación generado y enviado: usuarioId={UserId}", usuario.UsuarioId);
            else
                _logger.LogWarning("Código de recuperación generado pero email NO enviado: usuarioId={UserId}", usuario.UsuarioId);
        }

        public async Task<FalloAuth?> RestablecerPasswordAsync(ResetPasswordRequestDto request)
        {
            if (!EsPasswordSeguro(request.NewPassword, out var razon))
                return new FalloAuth(ErrorAuth.DatosInvalidos, razon);

            var now = Ahora();
            var resetToken = await _context.PasswordResetTokens
                .Include(t => t.Usuario)
                .FirstOrDefaultAsync(t =>
                    t.Token == request.Token &&
                    !t.Used &&
                    t.ExpiresAtUtc > now);

            if (resetToken == null)
            {
                _logger.LogWarning("Intento de reset con token inválido o expirado");
                return new FalloAuth(ErrorAuth.DatosInvalidos, "El código es inválido o ha expirado. Solicita uno nuevo.");
            }

            if (resetToken.Usuario == null)
                return new FalloAuth(ErrorAuth.DatosInvalidos, "Usuario no encontrado");

            resetToken.Usuario.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword, workFactor: 12);
            resetToken.Usuario.FechaUltimaActualizacion = now;
            resetToken.Used = true;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Contraseña restablecida: usuarioId={UserId}", resetToken.UsuarioId);
            return null;
        }

        private static FalloAuth UsuarioNoEncontrado => new(ErrorAuth.NoEncontrado, "Usuario no encontrado");

        private static DateTime Ahora() => DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);

        private Task<Usuario?> UsuarioPorIdAsync(int usuarioId) =>
            _context.Usuarios.FirstOrDefaultAsync(u => u.UsuarioId == usuarioId);

        private async Task<Usuario?> UsuarioPorEmailAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return null;

            var normalizado = email.Trim().ToLower();
            return await _context.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizado);
        }

        private async Task<Usuario> CrearUsuarioAsync(Usuario usuario)
        {
            usuario.FechaRegistro = Ahora();
            _context.Usuarios.Add(usuario);
            await _context.SaveChangesAsync();
            return usuario;
        }

        /// <summary>Registra la sesión, el inicio de sesión y un refresh token nuevo para el usuario ya autenticado.</summary>
        private async Task<LoginResponseDto> IniciarSesionAsync(Usuario usuario, string ip, string? userAgent)
        {
            var (token, expiresAt) = _jwtTokenService.Generate(usuario);

            _context.Sesiones.Add(new Sesion
            {
                UsuarioId = usuario.UsuarioId,
                TokenSesion = token,
                FechaExpiracion = DateTime.SpecifyKind(expiresAt, DateTimeKind.Unspecified),
                FechaCreacion = Ahora(),
                Activa = true,
                Ipaddress = ip,
                UserAgent = userAgent
            });
            await _context.SaveChangesAsync();
            await _sesionesService.LimpiarSesionesExpiradasAsync();

            var refreshToken = GenerarRefreshToken();
            _context.RefreshTokens.Add(NuevoRefreshToken(usuario.UsuarioId, refreshToken));
            _context.RegistrosLogin.Add(new RegistroLogin
            {
                UsuarioId = usuario.UsuarioId,
                FechaLogin = Ahora(),
                Ip = ip
            });
            await _context.SaveChangesAsync();

            return new LoginResponseDto
            {
                Token = token,
                ExpiresAt = expiresAt.ToString("o"),
                RefreshToken = refreshToken,
                Usuario = Mapear(usuario)
            };
        }

        private static RefreshToken NuevoRefreshToken(int usuarioId, string token) => new()
        {
            UsuarioId = usuarioId,
            Token = token,
            ExpiresAt = DateTime.SpecifyKind(DateTime.UtcNow.AddDays(7), DateTimeKind.Unspecified),
            CreatedAt = Ahora(),
            IsRevoked = false
        };

        private static UsuarioDto Mapear(Usuario usuario) => new()
        {
            UsuarioId = usuario.UsuarioId,
            NombreCompleto = usuario.NombreCompleto,
            Email = usuario.Email,
            FechaRegistro = usuario.FechaRegistro,
            Rol = usuario.Rol.ToString(),
            TienePassword = TienePassword(usuario)
        };

        private static bool TienePassword(Usuario usuario) =>
            usuario.PasswordHash.StartsWith("$2");

        private static bool EsPasswordSeguro(string password, out string mensaje)
        {
            if (password.Length < 8)
            {
                mensaje = "La contraseña debe tener al menos 8 caracteres";
                return false;
            }
            if (!password.Any(char.IsUpper))
            {
                mensaje = "La contraseña debe contener al menos una letra mayúscula";
                return false;
            }
            if (!password.Any(char.IsDigit))
            {
                mensaje = "La contraseña debe contener al menos un número";
                return false;
            }
            if (!password.Any(c => SpecialChars.Contains(c)))
            {
                mensaje = "La contraseña debe contener al menos un carácter especial (!@#$%^&*...)";
                return false;
            }
            mensaje = string.Empty;
            return true;
        }

        private static string GenerateSecureToken()
        {
            var bytes = new byte[4];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            var number = Math.Abs(BitConverter.ToInt32(bytes, 0)) % 900000 + 100000;
            return number.ToString();
        }

        private static string GenerarRefreshToken()
        {
            var bytes = new byte[64];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes);
        }

        private static bool IsValidEmail(string email)
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                return addr.Address == email;
            }
            catch
            {
                return false;
            }
        }
    }
}

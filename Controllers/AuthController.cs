using HoneyBack.DTOs.Auth;
using HoneyBack.Extensions;
using HoneyBack.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HoneyBack.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private const string CookieRefresh = "refresh_token";

        private readonly IAuthService _authService;
        private readonly IWebHostEnvironment _env;

        public AuthController(IAuthService authService, IWebHostEnvironment env)
        {
            _authService = authService;
            _env = env;
        }

        [HttpPost("login")]
        [EnableRateLimiting("auth")]
        public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginRequestDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { message = ObtenerPrimerError(ModelState) });

            return SesionIniciada(await _authService.LoginAsync(request, Ip(), UserAgentRecortado()));
        }

        [HttpPost("register")]
        [EnableRateLimiting("auth")]
        public async Task<ActionResult<RegisterResponseDto>> Register([FromBody] RegisterRequestDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { message = ObtenerPrimerError(ModelState) });

            var resultado = await _authService.RegistrarAsync(request, Ip());
            if (resultado.Fallo is not null)
                return Error(resultado.Fallo);

            return CreatedAtAction(nameof(Register), new { id = resultado.Valor!.UsuarioId }, resultado.Valor);
        }

        [HttpGet("me")]
        [Authorize]
        public async Task<ActionResult<UsuarioDto>> GetCurrentUser()
        {
            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Token inválido" });

            var resultado = await _authService.ObtenerUsuarioAsync(userId.Value);
            return resultado.Fallo is not null ? Error(resultado.Fallo) : Ok(resultado.Valor);
        }

        [HttpDelete("cuenta")]
        [Authorize]
        [EnableRateLimiting("auth")]
        public async Task<ActionResult> EliminarCuenta([FromBody] EliminarCuentaDto? request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { message = ObtenerPrimerError(ModelState) });

            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Token inválido" });

            var fallo = await _authService.EliminarCuentaAsync(userId.Value, request?.Password);
            if (fallo is not null)
                return Error(fallo);

            Response.Cookies.Delete(CookieRefresh);
            return NoContent();
        }

        [HttpPost("cambiar-password")]
        [Authorize]
        public async Task<ActionResult> CambiarPassword([FromBody] CambiarPasswordDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { message = ObtenerPrimerError(ModelState) });

            var userId = User.GetUserId();
            if (!userId.HasValue)
                return Unauthorized(new { message = "Token inválido" });

            var fallo = await _authService.CambiarPasswordAsync(userId.Value, request);
            return fallo is not null ? Error(fallo) : Ok(new { message = "Contraseña actualizada exitosamente" });
        }

        [HttpPost("logout")]
        [Authorize]
        public async Task<ActionResult> Logout()
        {
            var token = Request.Headers["Authorization"].ToString().Replace("Bearer ", "");
            if (string.IsNullOrEmpty(token))
                return BadRequest(new { message = "Token no proporcionado" });

            await _authService.CerrarSesionAsync(User.GetUserId(), token, Ip());
            return Ok(new { message = "Sesión cerrada exitosamente" });
        }

        [HttpPost("refresh")]
        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequestDto? request)
        {
            // Acepta el refresh token desde la cookie HttpOnly (producción) o desde el cuerpo (desarrollo).
            var tokenValue = Request.Cookies[CookieRefresh] ?? request?.RefreshToken;
            if (string.IsNullOrWhiteSpace(tokenValue))
                return Unauthorized(new { message = "Refresh token no proporcionado." });

            var resultado = await _authService.RenovarTokenAsync(tokenValue, Ip());
            if (resultado.Fallo is not null)
                return Error(resultado.Fallo);

            EscribirCookieRefresh(resultado.Valor!.RefreshToken);
            return Ok(resultado.Valor);
        }

        [HttpPost("forgot-password")]
        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequestDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { message = ObtenerPrimerError(ModelState) });

            await _authService.SolicitarRecuperacionAsync(request.Email, Ip());
            return Ok(new { message = "Si el email está registrado, recibirás un código de recuperación en tu correo." });
        }

        [HttpPost("reset-password")]
        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequestDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { message = ObtenerPrimerError(ModelState) });

            var fallo = await _authService.RestablecerPasswordAsync(request);
            return fallo is not null
                ? Error(fallo)
                : Ok(new { message = "Contraseña restablecida exitosamente. Ya puedes iniciar sesión." });
        }

        [HttpPost("google")]
        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        public async Task<ActionResult<LoginResponseDto>> GoogleLogin([FromBody] GoogleLoginRequestDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(new { message = ObtenerPrimerError(ModelState) });

            return SesionIniciada(await _authService.LoginConGoogleAsync(request.IdToken, Ip(), UserAgentRecortado()));
        }

        private ActionResult SesionIniciada(ResultadoAuth<LoginResponseDto> resultado)
        {
            if (resultado.Fallo is not null)
                return Error(resultado.Fallo);

            EscribirCookieRefresh(resultado.Valor!.RefreshToken);
            return Ok(resultado.Valor);
        }

        private ObjectResult Error(FalloAuth fallo)
        {
            var cuerpo = new { message = fallo.Mensaje };
            return fallo.Error switch
            {
                ErrorAuth.NoAutorizado => Unauthorized(cuerpo),
                ErrorAuth.NoEncontrado => NotFound(cuerpo),
                ErrorAuth.Conflicto => Conflict(cuerpo),
                ErrorAuth.ServicioNoDisponible => StatusCode(StatusCodes.Status503ServiceUnavailable, cuerpo),
                _ => BadRequest(cuerpo)
            };
        }

        /// <summary>El refresh token viaja en una cookie HttpOnly, fuera del alcance de JavaScript.</summary>
        private void EscribirCookieRefresh(string refreshToken)
        {
            Response.Cookies.Append(CookieRefresh, refreshToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = !_env.IsDevelopment(),
                SameSite = _env.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.Strict,
                Expires = DateTimeOffset.UtcNow.AddDays(7)
            });
        }

        private string Ip() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        private string? UserAgentRecortado()
        {
            var userAgent = Request.Headers.UserAgent.ToString();
            return string.IsNullOrWhiteSpace(userAgent) ? null : userAgent[..Math.Min(userAgent.Length, 500)];
        }

        private static string ObtenerPrimerError(Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary modelState)
        {
            return modelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault() ?? "Datos inválidos";
        }
    }
}

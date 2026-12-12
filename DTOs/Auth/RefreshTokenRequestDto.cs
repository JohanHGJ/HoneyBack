using System.ComponentModel.DataAnnotations;

namespace HoneyBack.DTOs.Auth;

public class RefreshTokenRequestDto
{
    [StringLength(200, ErrorMessage = "Token inválido")]
    public string? RefreshToken { get; set; }
}

public class RefreshTokenResponseDto
{
    public string AccessToken { get; set; } = null!;
    public string ExpiresAt { get; set; } = null!;
    public string RefreshToken { get; set; } = null!;
}

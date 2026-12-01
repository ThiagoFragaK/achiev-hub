namespace achiev_hub.Server.Application.Auth;

public class LoginRequest
{
    public string SteamId { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class AuthUserDto
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? SteamId { get; set; }
    public string Role { get; set; } = string.Empty;
    public bool ShowGoals { get; set; }
}

public class LoginResponseDto
{
    public string AccessToken { get; set; } = string.Empty;
    public string TokenType { get; set; } = "Bearer";
    public AuthUserDto User { get; set; } = null!;
}

/// <summary>Result of Steam OpenID callback after login/link and exchange-code creation.</summary>
public sealed class SteamOpenIdCompleteDto
{
    public LoginResponseDto Login { get; set; } = null!;
    public string ExchangeCode { get; set; } = string.Empty;
}

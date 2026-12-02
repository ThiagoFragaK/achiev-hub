namespace achiev_hub.Server.Application.Auth;

public class SendPasswordResetCodeRequest
{
    public string Email { get; set; } = string.Empty;
    public string SteamId { get; set; } = string.Empty;
}

public class ConfirmPasswordResetCodeRequest
{
    public string Email { get; set; } = string.Empty;
    public string SteamId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public class ConfirmPasswordResetCodeResponseDto
{
    public string PasswordResetToken { get; set; } = string.Empty;
}

public class ResetPasswordRequest
{
    public string Email { get; set; } = string.Empty;
    public string SteamId { get; set; } = string.Empty;
    public string PasswordResetToken { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

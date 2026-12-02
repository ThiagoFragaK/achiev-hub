namespace achiev_hub.Server.Application.Auth.Interfaces;

public interface IPasswordResetService
{
    Task<object> SendCodeAsync(string email, string steamId, CancellationToken cancellationToken = default);
    Task<object> ConfirmCodeAsync(string email, string steamId, string code, CancellationToken cancellationToken = default);
    Task<object> ResetPasswordAsync(
        string email,
        string steamId,
        string passwordResetToken,
        string password,
        CancellationToken cancellationToken = default);
}

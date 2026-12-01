using achiev_hub.Server.Application.Auth;

namespace achiev_hub.Server.Application.Auth.Interfaces;

public interface IAuthenticationService
{
    Task<object> LoginAsync(string steamId, string password, CancellationToken cancellationToken = default);
    Task<object> LoginWithVerifiedSteamIdAsync(string steamId, CancellationToken cancellationToken = default);
    Task<object> LinkVerifiedSteamIdAsync(int userId, string steamId, CancellationToken cancellationToken = default);
    Task LogoutAsync(int userId, CancellationToken cancellationToken = default);

    Task<AuthUserDto?> GetCurrentUserAsync(int userId, CancellationToken cancellationToken = default);

    Task<int?> GetTokenVersionAsync(int userId, CancellationToken cancellationToken = default);

    Task BeginSteamLinkAsync(int userId, string state, CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes OpenID callback: optional link consume, login/link, creates exchange code.
    /// Returns LoginResponseDto on success or AuthError.
    /// </summary>
    Task<object> CompleteSteamOpenIdAsync(
        string steamId,
        string? linkStateCookie,
        CancellationToken cancellationToken = default);

    Task<object> ExchangeSteamCodeAsync(string code, CancellationToken cancellationToken = default);
}

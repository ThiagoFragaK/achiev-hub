using Microsoft.AspNetCore.Http;

namespace achiev_hub.Server.Application.Auth.Interfaces;

public interface ISteamOpenIdValidator
{
    string CreateState();

    Task<Uri> BuildLoginRedirectUriAsync(
        string state,
        HttpRequest request,
        CancellationToken cancellationToken = default);

    Task<SteamOpenIdResult> ValidateCallbackAsync(
        IQueryCollection query,
        string? stateFromCookie,
        CancellationToken cancellationToken = default);
}

public sealed record SteamOpenIdResult(bool Success, string? SteamId, string? Error)
{
    public static SteamOpenIdResult Ok(string steamId) => new(true, steamId, null);
    public static SteamOpenIdResult Fail(string error) => new(false, null, error);
}

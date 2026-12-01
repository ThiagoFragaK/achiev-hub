namespace achiev_hub.Server.Application.Auth.Interfaces;

public interface IAuthOneTimeTokenRepository
{
    /// <summary>Inserts a token. Returns false if a row with the same purpose+key already exists.</summary>
    Task<bool> TryInsertAsync(
        string purpose,
        string key,
        string? payload,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken = default);

    /// <summary>Reads payload without consuming. Returns null if missing, expired, or already consumed.</summary>
    Task<string?> TryGetPayloadAsync(
        string purpose,
        string key,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically marks the token consumed and returns its payload.
    /// Returns Success=false if missing, expired, or already consumed.
    /// </summary>
    Task<(bool Success, string? Payload)> TryConsumeAsync(
        string purpose,
        string key,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes expired and already-consumed one-time tokens. Returns rows removed.</summary>
    Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default);
}

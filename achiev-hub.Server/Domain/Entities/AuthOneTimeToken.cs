using achiev_hub.Server.Domain.Interfaces;

namespace achiev_hub.Server.Domain.Entities;

public class AuthOneTimeToken : IEntity
{
    public int Id { get; set; }
    public string Purpose { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string? Payload { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}

public static class AuthOneTimeTokenPurposes
{
    public const string State = "state";
    public const string Nonce = "nonce";
    public const string Exchange = "exchange";
    public const string Link = "link";
}

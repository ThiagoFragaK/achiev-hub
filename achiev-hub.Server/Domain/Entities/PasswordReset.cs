using achiev_hub.Server.Domain.Interfaces;

namespace achiev_hub.Server.Domain.Entities;

public class PasswordReset : IEntity
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string SteamId { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime LastSentAt { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public string? ConsumeTokenHash { get; set; }
    public DateTime? ConsumeTokenExpiresAt { get; set; }
    public int FailedAttempts { get; set; }
    public DateTime? LockedUntil { get; set; }
}

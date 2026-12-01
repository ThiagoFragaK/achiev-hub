using achiev_hub.Server.Domain.Interfaces;

namespace achiev_hub.Server.Domain.Entities;

/// <summary>Per-user daily manual achievement-sync counters (Postgres-backed; replaces in-memory cache).</summary>
public class ManualSyncRateLimit : IEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public DateOnly Day { get; set; }
    public int Count { get; set; }
    public DateTimeOffset LastSyncAt { get; set; }

    public User User { get; set; } = null!;
}

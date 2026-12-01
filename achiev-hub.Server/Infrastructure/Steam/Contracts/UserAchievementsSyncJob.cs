namespace achiev_hub.Server.Infrastructure.Steam.Contracts;

/// <summary>Sync achievements for a single owned game.</summary>
public class UserAchievementsSyncJob
{
    public Guid JobId { get; set; } = Guid.NewGuid();

    public int UserId { get; set; }

    public string SteamId { get; set; } = string.Empty;

    public int AppId { get; set; }

    /// <summary>One of <see cref="SyncJobPriorities"/> values. Routes to high/low achievements queues.</summary>
    public string Priority { get; set; } = SyncJobPriorities.Low;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int RetryCount { get; set; }
}

public static class SyncJobPriorities
{
    public const string High = "high";
    public const string Low = "low";

    public static bool IsHigh(string? priority) =>
        string.Equals(priority, High, StringComparison.OrdinalIgnoreCase);
}

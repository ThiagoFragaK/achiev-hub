using achiev_hub.Server.Domain.Entities;

namespace achiev_hub.Server.Application.Achievements;

public class AchievementRecordDto
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public string ApiName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrlLock { get; set; }
    public string? ImageUrlUnlock { get; set; }
    public decimal? GlobalPercentage { get; set; }
}

public class AchievementDetailsDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Icon { get; set; }
    public decimal? GlobalPercentage { get; set; }
    public bool Unlocked { get; set; }
    public string? UnlockedAt { get; set; }
    public int AppId { get; set; }
    public string GameName { get; set; } = string.Empty;
    public bool InActiveGoal { get; set; }
    public int? ActiveGoalId { get; set; }
    public int ActiveGoalAchievementCount { get; set; }
    public GoalAchievementStatus? GoalAchievementStatus { get; set; }
}

public class CreateAchievementRequest
{
    public int GameId { get; set; }
    public string ApiName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrlLock { get; set; }
    public string? ImageUrlUnlock { get; set; }
    public decimal? GlobalPercentage { get; set; }
}

public class UpdateAchievementRequest
{
    public int GameId { get; set; }
    public string ApiName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrlLock { get; set; }
    public string? ImageUrlUnlock { get; set; }
    public decimal? GlobalPercentage { get; set; }
}

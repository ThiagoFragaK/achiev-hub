namespace achiev_hub.Server.Infrastructure.Options;

public class PostmarkOptions
{
    public const string SectionName = "Postmark";

    public string ServerToken { get; set; } = string.Empty;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = "Achievements Hub";
}

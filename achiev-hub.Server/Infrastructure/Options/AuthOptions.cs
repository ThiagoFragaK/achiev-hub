namespace achiev_hub.Server.Infrastructure.Options;

public class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>
    /// When true, registration requires a verified email token.
    /// Default true; set false only in local Development config (e.g. appsettings.Development.local.json).
    /// </summary>
    public bool RequireEmailVerification { get; set; } = true;
}

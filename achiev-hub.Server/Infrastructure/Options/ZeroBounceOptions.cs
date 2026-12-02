namespace achiev_hub.Server.Infrastructure.Options;

public class ZeroBounceOptions
{
    public const string SectionName = "ZeroBounce";

    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.zerobounce.net/v2";
}

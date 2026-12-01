using System.Text.RegularExpressions;

namespace achiev_hub.Server.Application.Common;

/// <summary>
/// Steam CDN helpers: persist icon stems (40-char hashes or named filenames); rebuild absolute URLs at read time.
/// </summary>
public static partial class SteamMediaUrls
{
    /// <summary>Matches achievements.ImageUrlLock / ImageUrlUnlock column width.</summary>
    public const int MaxStorageHashLength = 90;

    private const string AppIconCdn =
        "https://media.steampowered.com/steamcommunity/public/images/apps";

    private const string HeaderCdn =
        "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps";

    [GeneratedRegex(@"([0-9a-f]{40})(?:\.jpe?g)?(?:\?.*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HashTailRegex();

    /// <summary>
    /// Extracts a storage stem from a Steam CDN URL or bare hash/filename.
    /// Never returns a full URL (those exceed the DB column and break sync).
    /// </summary>
    public static string? ToStorageHash(string? hashOrUrl)
    {
        if (string.IsNullOrWhiteSpace(hashOrUrl))
        {
            return null;
        }

        var value = hashOrUrl.Trim();

        var hashMatch = HashTailRegex().Match(value);
        if (hashMatch.Success)
        {
            return hashMatch.Groups[1].Value;
        }

        var stem = ExtractFileStem(value);
        if (string.IsNullOrWhiteSpace(stem))
        {
            return null;
        }

        stem = stem.Trim();
        return stem.Length > MaxStorageHashLength ? null : stem;
    }

    private static string? ExtractFileStem(string value)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            var fromPath = Path.GetFileNameWithoutExtension(uri.AbsolutePath);
            return string.IsNullOrWhiteSpace(fromPath) ? null : fromPath;
        }

        var normalized = value.Replace('\\', '/');
        var fileName = normalized.Contains('/', StringComparison.Ordinal)
            ? normalized[(normalized.LastIndexOf('/') + 1)..]
            : normalized;

        if (fileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            return Path.GetFileNameWithoutExtension(fileName);
        }

        return string.IsNullOrWhiteSpace(fileName) ? null : fileName;
    }

    public static string? AppIconUrl(string? appId, string? hashOrUrl)
    {
        if (string.IsNullOrWhiteSpace(hashOrUrl))
        {
            return null;
        }

        var value = hashOrUrl.Trim();
        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        if (string.IsNullOrWhiteSpace(appId))
        {
            return value;
        }

        var hash = ToStorageHash(value) ?? value;
        return $"{AppIconCdn}/{appId.Trim()}/{hash}.jpg";
    }

    public static string? HeaderImageUrl(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId))
        {
            return null;
        }

        return $"{HeaderCdn}/{appId.Trim()}/header.jpg";
    }

    public static string RequireTrimmedKey(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{fieldName} is required.", fieldName);
        }

        return value.Trim();
    }
}

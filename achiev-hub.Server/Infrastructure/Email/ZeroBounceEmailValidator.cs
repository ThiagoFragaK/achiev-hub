using System.Text.Json;
using System.Text.Json.Serialization;
using achiev_hub.Server.Application.Common.Interfaces;
using achiev_hub.Server.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace achiev_hub.Server.Infrastructure.Email;

public class ZeroBounceEmailValidator : IEmailAddressValidator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly ZeroBounceOptions _options;
    private readonly ILogger<ZeroBounceEmailValidator> _logger;

    public ZeroBounceEmailValidator(
        HttpClient httpClient,
        IOptions<ZeroBounceOptions> options,
        ILogger<ZeroBounceEmailValidator> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (_httpClient.Timeout == Timeout.InfiniteTimeSpan || _httpClient.Timeout > TimeSpan.FromSeconds(35))
        {
            _httpClient.Timeout = TimeSpan.FromSeconds(35);
        }
    }

    public async Task<bool> IsValidForDeliveryAsync(string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            _logger.LogWarning("ZeroBounce ApiKey is not configured. Rejecting email validation.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "https://api.zerobounce.net/v2"
            : _options.BaseUrl.TrimEnd('/');

        var requestUri =
            $"{baseUrl}/validate?api_key={Uri.EscapeDataString(_options.ApiKey)}" +
            $"&email={Uri.EscapeDataString(email)}" +
            "&ip_address=";

        try
        {
            using var response = await _httpClient.GetAsync(requestUri, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError(
                    "ZeroBounce validate failed with HTTP {StatusCode} for email {Email}.",
                    (int)response.StatusCode,
                    email);
                return false;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var payload = await JsonSerializer.DeserializeAsync<ZeroBounceValidateResponse>(
                stream,
                JsonOptions,
                cancellationToken);

            if (payload is null || string.IsNullOrWhiteSpace(payload.Status))
            {
                _logger.LogError("ZeroBounce validate returned an empty payload for email {Email}.", email);
                return false;
            }

            var isValid = string.Equals(payload.Status, "valid", StringComparison.OrdinalIgnoreCase);
            if (!isValid)
            {
                _logger.LogInformation(
                    "ZeroBounce rejected email {Email} with status {Status} / sub_status {SubStatus}.",
                    email,
                    payload.Status,
                    payload.SubStatus);
            }

            return isValid;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ZeroBounce validate threw for email {Email}.", email);
            return false;
        }
    }

    private sealed class ZeroBounceValidateResponse
    {
        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("sub_status")]
        public string? SubStatus { get; set; }
    }
}

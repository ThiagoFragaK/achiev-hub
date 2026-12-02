using achiev_hub.Server.Application.Common.Interfaces;
using achiev_hub.Server.Infrastructure.Options;
using Microsoft.Extensions.Options;
using PostmarkDotNet;
using PostmarkDotNet.Exceptions;

namespace achiev_hub.Server.Infrastructure.Email;

public class PostmarkEmailSender : IEmailSender
{
    private readonly PostmarkOptions _options;
    private readonly ILogger<PostmarkEmailSender> _logger;

    public PostmarkEmailSender(IOptions<PostmarkOptions> options, ILogger<PostmarkEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(
        string toEmail,
        string subject,
        string plainTextContent,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ServerToken))
        {
            _logger.LogWarning("Postmark ServerToken is not configured. Skipping email to {Email}.", toEmail);
            throw new InvalidOperationException("Email sending is not configured.");
        }

        if (string.IsNullOrWhiteSpace(_options.FromEmail))
        {
            _logger.LogWarning("Postmark FromEmail is not configured. Skipping email to {Email}.", toEmail);
            throw new InvalidOperationException("Email sending is not configured.");
        }

        var client = new PostmarkClient(_options.ServerToken);
        var message = new PostmarkMessage
        {
            From = string.IsNullOrWhiteSpace(_options.FromName)
                ? _options.FromEmail
                : $"{_options.FromName} <{_options.FromEmail}>",
            To = toEmail,
            Subject = subject,
            TextBody = plainTextContent,
            TrackOpens = false
        };

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var result = await client.SendMessageAsync(message);
            if (result.Status != PostmarkStatus.Success)
            {
                _logger.LogError(
                    "Postmark failed with status {Status}: {Message}",
                    result.Status,
                    result.Message);
                throw new InvalidOperationException(UserFacingSendFailure(result.Message));
            }
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (PostmarkValidationException ex)
        {
            _logger.LogError(ex, "Postmark rejected email to {Email}", toEmail);
            throw new InvalidOperationException(UserFacingSendFailure(ex.Message), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Postmark send threw for {Email}", toEmail);
            throw new InvalidOperationException("Failed to send verification email.", ex);
        }
    }

    private static string UserFacingSendFailure(string? providerMessage)
    {
        if (!string.IsNullOrWhiteSpace(providerMessage)
            && providerMessage.Contains("pending approval", StringComparison.OrdinalIgnoreCase))
        {
            return "Email provider is pending approval and cannot send to that address yet. Use an address on your verified sending domain, or wait for Postmark approval.";
        }

        return "Failed to send verification email.";
    }
}

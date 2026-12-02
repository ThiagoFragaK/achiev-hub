using achiev_hub.Server.Application.Auth.Interfaces;
using achiev_hub.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace achiev_hub.Server.Infrastructure.Workers;

/// <summary>
/// Periodically removes expired/consumed auth one-time tokens and stale email verification /
/// password-reset rows so those tables do not grow without bound.
/// </summary>
public sealed class AuthDataPurgeWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    private static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(2);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AuthDataPurgeWorker> _logger;

    public AuthDataPurgeWorker(IServiceScopeFactory scopeFactory, ILogger<AuthDataPurgeWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(StartupDelay, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PurgeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Auth data purge failed");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task PurgeAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var tokens = scope.ServiceProvider.GetRequiredService<IAuthOneTimeTokenRepository>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var tokensRemoved = await tokens.PurgeExpiredAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var verificationsRemoved = await db.EmailVerifications
            .Where(v =>
                (v.VerifiedAt == null && v.ExpiresAt < now)
                || (v.ConsumeTokenExpiresAt != null && v.ConsumeTokenExpiresAt < now))
            .ExecuteDeleteAsync(cancellationToken);

        var passwordResetsRemoved = await db.PasswordResets
            .Where(r =>
                (r.VerifiedAt == null && r.ExpiresAt < now)
                || (r.ConsumeTokenExpiresAt != null && r.ConsumeTokenExpiresAt < now))
            .ExecuteDeleteAsync(cancellationToken);

        if (tokensRemoved > 0 || verificationsRemoved > 0 || passwordResetsRemoved > 0)
        {
            _logger.LogInformation(
                "Auth data purge removed {TokenCount} one-time tokens, {VerificationCount} email verifications, and {PasswordResetCount} password resets",
                tokensRemoved,
                verificationsRemoved,
                passwordResetsRemoved);
        }
        else
        {
            _logger.LogDebug("Auth data purge found nothing to remove");
        }
    }
}

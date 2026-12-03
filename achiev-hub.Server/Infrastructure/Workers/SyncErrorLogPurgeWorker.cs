using achiev_hub.Server.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace achiev_hub.Server.Infrastructure.Workers;

/// <summary>
/// Periodically removes <c>sync_error_logs</c> rows older than 30 days so the table does not grow without bound.
/// </summary>
public sealed class SyncErrorLogPurgeWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    private static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SyncErrorLogPurgeWorker> _logger;

    public SyncErrorLogPurgeWorker(IServiceScopeFactory scopeFactory, ILogger<SyncErrorLogPurgeWorker> logger)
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
                _logger.LogError(ex, "Sync error log purge failed");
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
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var cutoff = DateTimeOffset.UtcNow.Subtract(Retention);
        var removed = await db.SyncErrorLogs
            .Where(e => e.CreatedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        if (removed > 0)
        {
            _logger.LogInformation("Sync error log purge removed {Count} rows older than {Cutoff}", removed, cutoff);
        }
        else
        {
            _logger.LogDebug("Sync error log purge found nothing to remove");
        }
    }
}

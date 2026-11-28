using achiev_hub.Server.Infrastructure.Messaging.Interfaces;
using achiev_hub.Server.Infrastructure.Startup.Interfaces;
using RabbitMQ.Client;
using SteamSync.Shared.Messages;

namespace achiev_hub.Server.Infrastructure.Messaging;

/// <summary>
/// Declares every queue and dead-letter exchange in <see cref="SyncQueueNames"/> at startup.
/// Arguments must stay identical across deployments: RabbitMQ rejects a redeclare with different
/// arguments (PRECONDITION_FAILED).
/// After changing queue bounds (x-max-length / TTL), delete the existing queues once (or apply
/// matching policies) before restarting so declare succeeds.
/// </summary>
public sealed class RabbitMqTopologyInitializer : IStartupTask
{
    private static readonly (string Queue, string DeadLetterExchange, string DeadLetterQueue)[] QueuePairs =
    [
        (SyncQueueNames.Jobs, SyncQueueNames.DeadLetterExchange, SyncQueueNames.DeadLetterQueue),
        (SyncQueueNames.FirstSync, SyncQueueNames.FirstSyncDeadLetterExchange, SyncQueueNames.FirstSyncDeadLetterQueue),
        (SyncQueueNames.GamesListSync, SyncQueueNames.GamesListSyncDeadLetterExchange, SyncQueueNames.GamesListSyncDeadLetterQueue),
        (SyncQueueNames.UserAchievementsSyncHigh, SyncQueueNames.UserAchievementsSyncHighDeadLetterExchange, SyncQueueNames.UserAchievementsSyncHighDeadLetterQueue),
        (SyncQueueNames.UserAchievementsSyncLow, SyncQueueNames.UserAchievementsSyncLowDeadLetterExchange, SyncQueueNames.UserAchievementsSyncLowDeadLetterQueue),
        (SyncQueueNames.SyncLibrary, SyncQueueNames.SyncLibraryDeadLetterExchange, SyncQueueNames.SyncLibraryDeadLetterQueue),
        (SyncQueueNames.GlobalAchievementUpdate, SyncQueueNames.GlobalAchievementUpdateDeadLetterExchange, SyncQueueNames.GlobalAchievementUpdateDeadLetterQueue)
    ];

    private readonly IRabbitMqConnectionFactory _connectionFactory;
    private readonly ILogger<RabbitMqTopologyInitializer> _logger;

    public RabbitMqTopologyInitializer(
        IRabbitMqConnectionFactory connectionFactory,
        ILogger<RabbitMqTopologyInitializer> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public string Name => "RabbitMQ topology";

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        foreach (var (queue, deadLetterExchange, deadLetterQueue) in QueuePairs)
        {
            await DeclareQueuePairAsync(channel, queue, deadLetterExchange, deadLetterQueue, cancellationToken);
            _logger.LogInformation(
                "Declared queue {Queue} with dead-letter exchange {DeadLetterExchange} -> {DeadLetterQueue}",
                queue,
                deadLetterExchange,
                deadLetterQueue);
        }

        await channel.CloseAsync(cancellationToken);
        await connection.CloseAsync(cancellationToken);
    }

    private static async Task DeclareQueuePairAsync(
        IChannel channel,
        string queue,
        string deadLetterExchange,
        string deadLetterQueue,
        CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(
            exchange: deadLetterExchange,
            type: ExchangeType.Fanout,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var dlqArgs = new Dictionary<string, object?>
        {
            ["x-max-length"] = 5_000,
            ["x-overflow"] = "drop-head",
            ["x-message-ttl"] = (int)TimeSpan.FromDays(7).TotalMilliseconds
        };

        await channel.QueueDeclareAsync(
            queue: deadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: dlqArgs,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: deadLetterQueue,
            exchange: deadLetterExchange,
            routingKey: string.Empty,
            cancellationToken: cancellationToken);

        var args = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = deadLetterExchange,
            ["x-max-length"] = 10_000,
            ["x-overflow"] = "drop-head"
        };

        await channel.QueueDeclareAsync(
            queue: queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: args,
            cancellationToken: cancellationToken);
    }
}

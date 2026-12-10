using achiev_hub.Server.Infrastructure.Messaging.Interfaces;
using achiev_hub.Server.Infrastructure.Options;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace achiev_hub.Server.Infrastructure.Messaging;

public sealed class RabbitMqConnectionFactory : IRabbitMqConnectionFactory
{
    private readonly RabbitMqOptions _options;

    public RabbitMqConnectionFactory(IOptions<RabbitMqOptions> options)
    {
        _options = options.Value;
    }

    public Task<IConnection> CreateConnectionAsync(CancellationToken cancellationToken = default)
    {
        var factory = CreateFactory();
        return factory.CreateConnectionAsync(cancellationToken);
    }

    private ConnectionFactory CreateFactory()
    {
        ConnectionFactory factory;
        if (!string.IsNullOrWhiteSpace(_options.Url))
        {
            factory = new ConnectionFactory { Uri = new Uri(_options.Url) };
        }
        else
        {
            factory = new ConnectionFactory
            {
                HostName = _options.Host,
                Port = _options.Port,
                UserName = _options.Username,
                Password = _options.Password,
                VirtualHost = string.IsNullOrWhiteSpace(_options.VirtualHost) ? "/" : _options.VirtualHost
            };
        }

        // Default was implicit 60s (~30s idle frames). Explicit HeartbeatSeconds (default 120)
        // moves idle egress to ~60s so Railway square-wave can be correlated to AMQP heartbeats.
        var heartbeatSeconds = _options.HeartbeatSeconds > 0 ? _options.HeartbeatSeconds : 120;
        factory.RequestedHeartbeat = TimeSpan.FromSeconds(heartbeatSeconds);
        return factory;
    }
}

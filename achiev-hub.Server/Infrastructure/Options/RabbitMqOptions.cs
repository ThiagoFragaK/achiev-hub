namespace achiev_hub.Server.Infrastructure.Options;

public class RabbitMqOptions
{
    public const string SectionName = "RabbitMQ";

    public string Host { get; set; } = "localhost";
    public ushort Port { get; set; } = 5672;
    public string Username { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";
    public string? Url { get; set; }

    /// <summary>
    /// AMQP heartbeat interval in seconds. Client sends frames about every half of this
    /// when idle (60 → ~30s egress; 120 → ~60s). Explicit so idle square-wave traffic is tunable.
    /// </summary>
    public int HeartbeatSeconds { get; set; } = 120;
}

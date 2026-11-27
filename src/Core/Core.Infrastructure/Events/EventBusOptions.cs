namespace Core.Infrastructure.Events;

/// <summary>
/// Configuration options for the event bus provider.
/// </summary>
public class EventBusOptions
{
    public const string SectionName = "EventBus";

    /// <summary>
    /// Provider: "InProcess" (default) or "RabbitMQ"
    /// </summary>
    public string Provider { get; set; } = "InProcess";

    /// <summary>
    /// RabbitMQ connection string (required when Provider = "RabbitMQ")
    /// </summary>
    public string? RabbitMqConnectionString { get; set; }

    /// <summary>
    /// RabbitMQ host (alternative to connection string)
    /// </summary>
    public string? RabbitMqHost { get; set; } = "localhost";

    /// <summary>
    /// RabbitMQ username (required when Provider = "RabbitMQ" and RabbitMqConnectionString is unset)
    /// </summary>
    public string? RabbitMqUsername { get; set; }

    /// <summary>
    /// RabbitMQ password (required when Provider = "RabbitMQ" and RabbitMqConnectionString is unset)
    /// </summary>
    public string? RabbitMqPassword { get; set; }

    /// <summary>
    /// Maximum retry attempts before dead-lettering
    /// </summary>
    public int MaxRetryAttempts { get; set; } = 5;

    /// <summary>
    /// Whether to use the outbox pattern for guaranteed delivery
    /// </summary>
    public bool UseOutbox { get; set; } = true;
}

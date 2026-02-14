namespace Core.Application.Events;

/// <summary>
/// Marker interface for integration events that cross module boundaries.
/// Unlike domain events (in-process, same bounded context), integration events
/// can be published to external message brokers (RabbitMQ, Kafka, Azure Service Bus).
/// </summary>
public interface IIntegrationEvent
{
    /// <summary>
    /// Unique identifier for idempotent processing
    /// </summary>
    Guid EventId { get; }

    /// <summary>
    /// When the event occurred (UTC)
    /// </summary>
    DateTime OccurredOn { get; }

    /// <summary>
    /// Fully-qualified CLR type name for deserialization
    /// </summary>
    string EventType { get; }
}

/// <summary>
/// Base record for integration events. Inherit from this for concrete events.
/// <example>
/// public record OrderCreatedEvent(Guid OrderId, decimal Total) : IntegrationEvent;
/// </example>
/// </summary>
public record IntegrationEvent : IIntegrationEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTime OccurredOn { get; init; } = DateTime.UtcNow;
    public string EventType => GetType().FullName!;
}

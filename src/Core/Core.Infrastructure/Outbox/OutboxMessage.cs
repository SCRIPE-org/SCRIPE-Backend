namespace Core.Infrastructure.Outbox;

/// <summary>
/// Represents a domain/integration event that has been persisted to the outbox
/// in the same transaction as the business data change. Guarantees at-least-once delivery.
/// </summary>
public class OutboxMessage
{
    /// <summary>
    /// Unique ID for the outbox message
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Fully-qualified CLR type name of the event (for deserialization)
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// JSON-serialized event payload
    /// </summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// When the event originally occurred, represented as UTC. PostgreSQL persistence uses
    /// <c>timestamp with time zone</c> to match the Npgsql DateTime mapping.
    /// </summary>
    public DateTime OccurredOn { get; set; }

    /// <summary>
    /// When the message was successfully published (null = not yet processed), represented as UTC.
    /// </summary>
    public DateTime? ProcessedOn { get; set; }

    /// <summary>
    /// Number of publish retry attempts
    /// </summary>
    public int RetryCount { get; set; }

    /// <summary>
    /// Safe failure diagnostic, such as an exception type or fixed code. Never stores exception message text.
    /// </summary>
    public string? Error { get; set; }
}

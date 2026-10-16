namespace Core.Infrastructure.Outbox;

/// <summary>
/// Idempotent consumer record. Stores the EventId of a dispatched domain or integration event
/// after the consumer's business changes have been committed.
/// </summary>
public class InboxMessage
{
    /// <summary>
    /// The dispatched event ID (matches the event's stable <c>EventId</c>).
    /// </summary>
    public Guid EventId { get; set; }

    /// <summary>
    /// Stable, versioned handler/consumer identity that processed this event
    /// </summary>
    public string HandlerName { get; set; } = string.Empty;

    /// <summary>
    /// When the event was processed
    /// </summary>
    public DateTime ProcessedOn { get; set; }
}

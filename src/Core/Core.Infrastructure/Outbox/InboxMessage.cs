namespace Core.Infrastructure.Outbox;

/// <summary>
/// Idempotent consumer record. Stores the EventId of every processed integration event
/// to prevent double-processing when the same event is delivered more than once.
/// </summary>
public class InboxMessage
{
    /// <summary>
    /// The integration event ID (matches <c>IIntegrationEvent.EventId</c>)
    /// </summary>
    public Guid EventId { get; set; }

    /// <summary>
    /// The handler/consumer that processed this event
    /// </summary>
    public string HandlerName { get; set; } = string.Empty;

    /// <summary>
    /// When the event was processed
    /// </summary>
    public DateTime ProcessedOn { get; set; }
}

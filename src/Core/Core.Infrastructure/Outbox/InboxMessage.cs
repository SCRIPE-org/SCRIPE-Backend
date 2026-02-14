using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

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

/// <summary>
/// EF Core configuration for InboxMessage
/// </summary>
public class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("InboxMessages");

        // Composite key: same event can be processed by different handlers
        builder.HasKey(x => new { x.EventId, x.HandlerName });

        builder.Property(x => x.HandlerName).IsRequired().HasMaxLength(500);

        builder.Property(x => x.ProcessedOn).IsRequired();
    }
}

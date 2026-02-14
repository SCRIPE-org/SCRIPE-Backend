using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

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
    /// When the event originally occurred
    /// </summary>
    public DateTime OccurredOn { get; set; }

    /// <summary>
    /// When the message was successfully published (null = not yet processed)
    /// </summary>
    public DateTime? ProcessedOn { get; set; }

    /// <summary>
    /// Number of publish retry attempts
    /// </summary>
    public int RetryCount { get; set; }

    /// <summary>
    /// Last error message (if publish failed)
    /// </summary>
    public string? Error { get; set; }
}

/// <summary>
/// EF Core configuration for OutboxMessage
/// </summary>
public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Type).IsRequired().HasMaxLength(500);

        builder.Property(x => x.Content).IsRequired();

        builder.Property(x => x.OccurredOn).IsRequired();

        // Index for the processor to quickly find unprocessed messages
        builder
            .HasIndex(x => x.ProcessedOn)
            .HasFilter("[ProcessedOn] IS NULL")
            .HasDatabaseName("IX_OutboxMessages_Unprocessed");
    }
}

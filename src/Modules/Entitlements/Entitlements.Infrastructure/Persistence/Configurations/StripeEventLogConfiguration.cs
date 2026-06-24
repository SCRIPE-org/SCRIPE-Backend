using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for StripeEventLog records.
/// </summary>
public class StripeEventLogConfiguration : IEntityTypeConfiguration<StripeEventLog>
{
    public void Configure(EntityTypeBuilder<StripeEventLog> builder)
    {
        builder.ToTable("StripeEventLogs");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.StripeEventId).IsRequired().HasMaxLength(100);
        builder.Property(e => e.EventType).IsRequired().HasMaxLength(100);
        builder.Property(e => e.Status).IsRequired().HasMaxLength(20);
        builder.Property(e => e.ErrorMessage).HasMaxLength(2000);
        builder.Property(e => e.AttemptCount).IsRequired().HasDefaultValue(1);
        builder.Property(e => e.SafeMetadataJson).IsRequired().HasMaxLength(4000);

        builder.HasIndex(e => e.StripeEventId).IsUnique();
        builder.HasIndex(e => new { e.Status, e.ProcessedAt });
        builder.HasIndex(e => e.IsDeleted);
    }
}

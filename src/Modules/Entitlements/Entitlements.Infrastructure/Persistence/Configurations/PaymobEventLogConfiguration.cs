using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration mapping rules for the PaymobEventLog entity.
/// </summary>
public sealed class PaymobEventLogConfiguration : IEntityTypeConfiguration<PaymobEventLog>
{
    public void Configure(EntityTypeBuilder<PaymobEventLog> builder)
    {
        builder.ToTable("PaymobEventLogs");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.PaymobEventId).IsRequired().HasMaxLength(100);
        builder.Property(e => e.EventType).IsRequired().HasMaxLength(100);
        builder.Property(e => e.Status).IsRequired().HasMaxLength(20);
        builder.Property(e => e.ErrorMessage).HasMaxLength(2000);
        builder.Property(e => e.AttemptCount).IsRequired().HasDefaultValue(1);
        builder.Property(e => e.SafeMetadataJson).IsRequired().HasMaxLength(4000);

        builder.HasIndex(e => e.PaymobEventId).IsUnique();
        builder.HasIndex(e => new { e.Status, e.ProcessedAt });
        builder.HasIndex(e => e.IsDeleted);
    }
}

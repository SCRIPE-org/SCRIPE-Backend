
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TrialNotification records.
/// </summary>
public class TrialNotificationConfiguration : IEntityTypeConfiguration<TrialNotification>
{
    public void Configure(EntityTypeBuilder<TrialNotification> builder)
    {
        builder.ToTable("TrialNotifications");
        builder.HasKey(n => n.Id);

        builder.Property(n => n.Stage).IsRequired().HasMaxLength(50);
        builder.Property(n => n.SentToEmail).HasMaxLength(256);

        // One notification per subscription per stage
        builder.HasIndex(n => new { n.SubscriptionId, n.Stage }).IsUnique();
        builder.HasIndex(n => n.TenantId);
        builder.HasIndex(n => n.IsDeleted);
    }
}
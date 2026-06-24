using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for WebhookDeliveryLog records.
/// </summary>
public class WebhookDeliveryLogConfiguration : IEntityTypeConfiguration<WebhookDeliveryLog>
{
    public void Configure(EntityTypeBuilder<WebhookDeliveryLog> builder)
    {
        builder.ToTable("WebhookDeliveryLogs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EventType).HasMaxLength(200).IsRequired();
        builder.Property(x => x.RequestUrl).HasMaxLength(2048).IsRequired();
        builder.Property(x => x.ResponseBody).HasMaxLength(2048);
        builder.Property(x => x.ErrorMessage).HasMaxLength(2000);

        // Critical composite index for retry job: find Retrying + due items.
        // No HasFilter — cross-DB safe (Oracle doesn't support filtered indexes).
        builder.HasIndex(x => new { x.Status, x.NextRetryAt });
        builder.HasIndex(x => x.SubscriptionId);
        builder.HasIndex(x => x.EventDeliveryId);
        builder.HasIndex(x => x.EventTenantId);
        builder.HasIndex(x => x.CreatedAt);
        builder.HasIndex(x => new { x.SubscriptionId, x.CreatedAt });

        // FK cascade: deleting a subscription cascades to all its delivery logs
        builder.HasOne(x => x.Subscription)
            .WithMany()
            .HasForeignKey(x => x.SubscriptionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
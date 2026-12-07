using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Integrations.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for WebhookDeliveryLog records.
/// </summary>
public class WebhookDeliveryLogConfiguration : IEntityTypeConfiguration<WebhookDeliveryLog>
{
    public void Configure(EntityTypeBuilder<WebhookDeliveryLog> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EventType).HasMaxLength(200).IsRequired();
        builder.Property(x => x.RequestUrl).HasMaxLength(2048).IsRequired();
        builder.Property(x => x.ResponseBody).HasMaxLength(2048);
        builder.Property(x => x.ErrorMessage).HasMaxLength(2000);

        builder.HasIndex(x => new { x.Status, x.NextRetryAt });
        builder.HasIndex(x => x.SubscriptionId);
        builder.HasIndex(x => x.TenantId).HasDatabaseName("IX_wh_dlv_logs_tenant_id");
        builder.HasIndex(x => x.EventDeliveryId);
        builder.HasIndex(x => x.EventTenantId);
        builder.HasIndex(x => x.CreatedAt);
        builder.HasIndex(x => new { x.SubscriptionId, x.CreatedAt });

        builder
            .HasOne(x => x.Subscription)
            .WithMany()
            .HasForeignKey(x => x.SubscriptionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

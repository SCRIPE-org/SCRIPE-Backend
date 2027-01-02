using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Integrations.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for WebhookSubscription records.
/// </summary>
public class WebhookSubscriptionConfiguration : IEntityTypeConfiguration<WebhookSubscription>
{
    public void Configure(EntityTypeBuilder<WebhookSubscription> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Url).HasMaxLength(2048).IsRequired();
        builder
            .Property(x => x.Environment)
            .HasDefaultValue(Core.Domain.Enums.WebhookEnvironment.Production)
            .IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100);
        builder.Property(x => x.UseCase).HasMaxLength(50);
        builder.Property(x => x.IconKey).HasMaxLength(50);
        builder.Property(x => x.IconColor).HasMaxLength(32);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.Secret).HasMaxLength(128).IsRequired();
        builder.Property(x => x.PreviousSecret).HasMaxLength(128);
        builder.Property(x => x.LastDeliveryStatus).HasMaxLength(200);

        var eventsConverter =
            new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<
                string[],
                string
            >(
                v =>
                    System.Text.Json.JsonSerializer.Serialize(
                        v,
                        (System.Text.Json.JsonSerializerOptions?)null
                    ),
                v =>
                    System.Text.Json.JsonSerializer.Deserialize<string[]>(
                        v,
                        (System.Text.Json.JsonSerializerOptions?)null
                    ) ?? Array.Empty<string>()
            );

        var eventsComparer =
            new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<string[]>(
                (c1, c2) => c1 != null && c2 != null && c1.SequenceEqual(c2),
                c =>
                    c == null
                        ? 0
                        : c.Aggregate(0, (a, v) =>
                            HashCode.Combine(a, v != null ? v.GetHashCode() : 0)
                        ),
                c => c == null ? Array.Empty<string>() : c.ToArray()
            );

        builder
            .Property(x => x.Events)
            .HasMaxLength(4000)
            .HasConversion(eventsConverter, eventsComparer);

        builder
            .Property(x => x.Tags)
            .HasMaxLength(1000)
            .HasConversion(eventsConverter, eventsComparer)
            .HasDefaultValue(Array.Empty<string>())
            .IsRequired();

        builder.Property(x => x.SubscribeAllEvents).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.TimeoutSeconds).HasDefaultValue(30).IsRequired();
        builder
            .Property(x => x.RetryBackoffStrategy)
            .HasDefaultValue(Core.Domain.Enums.WebhookRetryBackoffStrategy.Exponential)
            .IsRequired();
        builder.Property(x => x.InitialRetryDelaySeconds).HasDefaultValue(10).IsRequired();
        builder.Property(x => x.MaxRetryDelaySeconds).HasDefaultValue(1800).IsRequired();
        builder.Property(x => x.DeadLetterEnabled).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.AlertingEnabled).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.AlertFailureRatePercent).HasDefaultValue(5).IsRequired();
        builder.Property(x => x.AlertWindowMinutes).HasDefaultValue(15).IsRequired();

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.IsActive);
        builder.HasIndex(x => new { x.IsActive, x.TenantId });
        builder.HasIndex(x => new { x.TenantId, x.OwnerUserId });
    }
}

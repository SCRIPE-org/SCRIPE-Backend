using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for RecurringBillingAttempt records.
/// </summary>
public sealed class RecurringBillingAttemptConfiguration
    : IEntityTypeConfiguration<RecurringBillingAttempt>
{
    public void Configure(EntityTypeBuilder<RecurringBillingAttempt> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SubjectType).HasConversion<string>().HasMaxLength(40);
        builder.Property(x => x.Gateway).HasConversion<string>().HasMaxLength(40);
        builder.Property(x => x.IdempotencyKey).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.GatewayOrderId).HasMaxLength(255);
        builder.Property(x => x.GatewayTransactionId).HasMaxLength(255);
        builder.Property(x => x.FailureReason).HasMaxLength(1000);
        builder.Property(x => x.ConcurrencyStamp).IsConcurrencyToken();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => new
        {
            x.Gateway,
            x.Status,
            x.ChargeStartedAt,
        });
        builder.HasIndex(x => new { x.SubscriptionId, x.BillingPeriodEndUtc });
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.GatewayOrderId);
        builder.HasIndex(x => x.GatewayTransactionId);
        builder.HasIndex(x => x.IsDeleted);
    }
}

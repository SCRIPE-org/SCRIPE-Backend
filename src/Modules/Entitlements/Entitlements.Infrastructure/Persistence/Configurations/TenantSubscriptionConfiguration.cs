using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantSubscription records.
/// </summary>
public class TenantSubscriptionConfiguration : IEntityTypeConfiguration<TenantSubscription>
{
    public void Configure(EntityTypeBuilder<TenantSubscription> builder)
    {
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Type).HasConversion<string>().HasMaxLength(50);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(50);

        builder.HasIndex(s => s.TenantId);
        builder.HasIndex(s => new
        {
            s.TenantId,
            s.Type,
            s.Status,
        });
        builder.HasIndex(s => s.EditionId);
        builder.HasIndex(s => s.IsDeleted);
        builder.HasIndex(s => s.TrialEndsAt);
        builder.HasIndex(s => s.GracePeriodEndsAt);

        builder.Property(s => s.ExpiryBehavior).HasConversion<string>().HasMaxLength(50);

        // Downgrade tracking
        builder.Property(s => s.DowngradedFromType).HasConversion<string>().HasMaxLength(50);

        builder
            .HasOne(s => s.DowngradedFromEdition)
            .WithMany()
            .HasForeignKey(s => s.DowngradedFromEditionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        // Pricing fields
        builder.Property(s => s.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(s => s.BaseAmount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder
            .Property(s => s.AdjustmentAmount)
            .HasPrecision(18, 2)
            .HasColumnType("decimal(18,2)");
        builder.Property(s => s.TotalAmount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(s => s.TotalAmountUsd).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder
            .Property(s => s.ExchangeRateToUsd)
            .HasPrecision(18, 6)
            .HasColumnType("decimal(18,6)");

        // Promotion tracking
        builder.Property(s => s.AppliedPromoCode).HasMaxLength(50);
        builder.Property(s => s.AppliedPromotionName).HasMaxLength(200);
        builder
            .Property(s => s.PromotionDiscount)
            .HasPrecision(18, 2)
            .HasColumnType("decimal(18,2)");

        // Payment gateway integration
        builder.Property(s => s.GatewayCustomerId).HasMaxLength(255);
        builder.Property(s => s.GatewaySubscriptionId).HasMaxLength(255);
        builder.HasIndex(s => s.GatewaySubscriptionId);

        // Refund tracking
        builder.Property(s => s.RefundType).HasConversion<string>().HasMaxLength(50);
        builder.Property(s => s.RefundAmount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(s => s.RefundReason).HasMaxLength(500);
        builder.Property(s => s.SuspensionReason).HasMaxLength(500);
    }
}

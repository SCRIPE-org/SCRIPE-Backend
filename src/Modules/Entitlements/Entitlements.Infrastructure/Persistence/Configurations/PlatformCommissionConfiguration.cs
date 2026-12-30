using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for PlatformCommission records.
/// </summary>
public class PlatformCommissionConfiguration : IEntityTypeConfiguration<PlatformCommission>
{
    public void Configure(EntityTypeBuilder<PlatformCommission> builder)
    {
        builder.HasKey(c => c.Id);

        builder.Property(c => c.StripePaymentIntentId).HasMaxLength(255).IsRequired();
        builder.Property(c => c.StripeTransferId).HasMaxLength(255);
        builder.Property(c => c.StripeChargeId).HasMaxLength(255);
        builder.Property(c => c.GrossAmount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder
            .Property(c => c.CommissionAmount)
            .HasPrecision(18, 2)
            .HasColumnType("decimal(18,2)");
        builder.Property(c => c.CommissionRate).HasPrecision(5, 4).HasColumnType("decimal(5,4)");
        builder.Property(c => c.NetAmount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(c => c.Currency).HasMaxLength(3).IsRequired();
        builder.Property(c => c.RefundedAmount).HasColumnType("decimal(18,2)");
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(30);

        builder.HasIndex(c => c.TenantId);
        builder.HasIndex(c => c.CustomerAccountSubscriptionId);
        builder.HasIndex(c => c.StripePaymentIntentId).IsUnique();
        builder.HasIndex(c => c.Status);
        builder.HasIndex(c => c.IsDeleted);
        builder.HasIndex(c => new { c.TenantId, c.CreatedAt }); // Commission dashboard queries

        builder
            .HasOne(c => c.CustomerAccountSubscription)
            .WithMany()
            .HasForeignKey(c => c.CustomerAccountSubscriptionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(c => c.TenantStripeAccount)
            .WithMany()
            .HasForeignKey(c => c.TenantStripeAccountId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for CustomerAccountSubscription records.
/// </summary>
public class CustomerAccountSubscriptionConfiguration : IEntityTypeConfiguration<CustomerAccountSubscription>
{
    public void Configure(EntityTypeBuilder<CustomerAccountSubscription> builder)
    {
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.ExternalRef).HasMaxLength(255);
        builder.Property(s => s.Notes).HasMaxLength(1000);
        builder.Property(s => s.PromotionCode).HasMaxLength(50);
        builder.Property(s => s.DiscountAmount).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(s => s.OriginalPrice).HasColumnType("decimal(18,2)");
        builder.Property(s => s.PaymentMethod).HasMaxLength(50);
        builder.Property(s => s.ExternalPaymentId).HasMaxLength(255);

        builder.HasIndex(s => new
        {
            s.CustomerAccountId,
            s.TenantId,
            s.Status,
        });
        builder.HasIndex(s => s.TenantId);
        builder.HasIndex(s => s.CustomerAccountId);
        builder.HasIndex(s => s.TenantPlanId);
        builder.HasIndex(s => s.Status);
        builder.HasIndex(s => s.ExpiresAt);
        builder.HasIndex(s => s.TrialEndsAt);
        builder.HasIndex(s => s.IsDeleted);

        // Promotion relationship (nullable — promotion may be deleted)
        builder
            .HasOne(s => s.Promotion)
            .WithMany()
            .HasForeignKey(s => s.PromotionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        // Ignore computed properties (not persisted)
        builder.Ignore(s => s.IsActive);
        builder.Ignore(s => s.IsExpiringSoon);
        builder.Ignore(s => s.DaysRemaining);
    }
}


using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantPlanPromotion records.
/// </summary>
public class TenantPlanPromotionConfiguration : IEntityTypeConfiguration<TenantPlanPromotion>
{
    public void Configure(EntityTypeBuilder<TenantPlanPromotion> builder)
    {
        builder.ToTable("TenantPlanPromotions");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.DiscountType).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.DiscountValue).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(p => p.MinimumAmount).HasColumnType("decimal(18,2)");
        builder.Property(p => p.ApplicableCycles).HasMaxLength(100);

        // Unique promo code per tenant
        builder.HasIndex(p => new { p.TenantId, p.Code }).IsUnique();
        builder.HasIndex(p => p.TenantId);
        builder.HasIndex(p => p.TenantPlanId);
        builder.HasIndex(p => p.IsDeleted);
    }
}
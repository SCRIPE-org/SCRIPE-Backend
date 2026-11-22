using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for EditionPromotion records.
/// </summary>
public class EditionPromotionConfiguration : IEntityTypeConfiguration<EditionPromotion>
{
    public void Configure(EntityTypeBuilder<EditionPromotion> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.DiscountValue).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(p => p.DiscountCurrency).HasConversion<string>().HasMaxLength(10);
        builder.Property(p => p.ApplicableCycle).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.PromoCode).HasMaxLength(50);

        // ── Stripe sync fields ──
        builder.Property(p => p.DurationType).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.StripeCouponId).HasMaxLength(255);
        builder.Property(p => p.StripePromotionCodeId).HasMaxLength(255);
        builder.Property(p => p.SyncStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.SyncError).HasMaxLength(500);

        builder
            .HasOne(p => p.Edition)
            .WithMany(e => e.Promotions)
            .HasForeignKey(p => p.EditionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasMany(p => p.Redemptions)
            .WithOne(r => r.Promotion)
            .HasForeignKey(r => r.PromotionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => p.EditionId);
        builder.HasIndex(p => p.IsActive);
        builder.HasIndex(p => p.IsDeleted);
        builder.HasIndex(p => p.SyncStatus);
        builder.HasIndex(p => p.StripeCouponId);

        // Unique promo code per edition.
        // Note: No HasFilter here — this index does not need one on any of the 3 providers.
        // Oracle's EF Core provider accepts HasFilter(...) into the model and then silently
        // drops it when generating DDL (neither emitting a WHERE clause nor raising an error),
        // so adding one for Oracle specifically would not take effect there anyway; see
        // reports/SCRIPE_CustomFields_Oracle_HasFilter_Finding.md in the superproject.
        // NULL values are inherently distinct in unique indexes across all 3 providers,
        // so NULL PromoCode rows won't cause constraint violations.
        builder.HasIndex(p => new { p.EditionId, p.PromoCode }).IsUnique();
    }
}

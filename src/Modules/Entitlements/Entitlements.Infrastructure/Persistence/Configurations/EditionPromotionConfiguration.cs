
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

public class EditionPromotionConfiguration : IEntityTypeConfiguration<EditionPromotion>
{
    public void Configure(EntityTypeBuilder<EditionPromotion> builder)
    {
        builder.ToTable("EditionPromotions");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.DiscountValue).HasColumnType("decimal(18,2)");
        builder.Property(p => p.DiscountCurrency).HasConversion<string>().HasMaxLength(10);
        builder.Property(p => p.ApplicableCycle).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.PromoCode).HasMaxLength(50);

        builder
            .HasOne(p => p.Edition)
            .WithMany(e => e.Promotions)
            .HasForeignKey(p => p.EditionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => p.EditionId);
        builder.HasIndex(p => p.IsActive);
        builder.HasIndex(p => p.IsDeleted);

        // Unique promo code per edition.
        // Note: No HasFilter — cross-DB safe (Oracle doesn't support filtered indexes).
        // NULL values are inherently distinct in unique indexes across all 3 providers,
        // so NULL PromoCode rows won't cause constraint violations.
        builder.HasIndex(p => new { p.EditionId, p.PromoCode }).IsUnique();
    }
}
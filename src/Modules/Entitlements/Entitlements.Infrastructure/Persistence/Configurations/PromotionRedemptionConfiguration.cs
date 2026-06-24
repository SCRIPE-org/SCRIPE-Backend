
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for PromotionRedemption records.
/// </summary>
public class PromotionRedemptionConfiguration : IEntityTypeConfiguration<PromotionRedemption>
{
    public void Configure(EntityTypeBuilder<PromotionRedemption> builder)
    {
        builder.ToTable("PromotionRedemptions");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.EmailHash).IsRequired().HasMaxLength(64);

        // ── Indexes ──
        builder.HasIndex(r => r.PromotionId);
        builder.HasIndex(r => r.TenantId);
        // FirstTimeOnly lookup: "has this email redeemed this promo before?"
        builder.HasIndex(r => new { r.PromotionId, r.EmailHash });
        builder.HasIndex(r => r.RedeemedAt);   // For 12-month TTL purge query

        // ── Navigation already configured on EditionPromotionConfiguration ──
    }
}

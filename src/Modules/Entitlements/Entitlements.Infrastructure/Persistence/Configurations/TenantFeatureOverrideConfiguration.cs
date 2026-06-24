
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantFeatureOverride records.
/// </summary>
public class TenantFeatureOverrideConfiguration : IEntityTypeConfiguration<TenantFeatureOverride>
{
    public void Configure(EntityTypeBuilder<TenantFeatureOverride> builder)
    {
        builder.ToTable("TenantFeatureOverrides");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Value).IsRequired().HasMaxLength(500);
        builder.Property(o => o.Reason).HasMaxLength(500);

        // One override per tenant per feature.
        // Note: Global query filter on AuditableEntity already excludes soft-deleted rows from queries.
        // The unique index allows duplicates among soft-deleted rows (acceptable for this use case).
        builder.HasIndex(o => new { o.TenantId, o.FeatureId }).IsUnique();
        builder.HasIndex(o => o.TenantId);
        builder.HasIndex(o => o.FeatureId);
        builder.HasIndex(o => o.IsDeleted);

        builder
            .HasOne(o => o.Feature)
            .WithMany()
            .HasForeignKey(o => o.FeatureId)
            .OnDelete(DeleteBehavior.Cascade);

        // 1:1 optional cost adjustment
        builder
            .HasOne(o => o.CostAdjustment)
            .WithOne(c => c.Override)
            .HasForeignKey<OverrideCostAdjustment>(c => c.OverrideId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
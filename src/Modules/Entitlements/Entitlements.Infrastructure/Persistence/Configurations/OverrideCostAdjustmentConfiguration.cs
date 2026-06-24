
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for OverrideCostAdjustment records.
/// </summary>
public class OverrideCostAdjustmentConfiguration : IEntityTypeConfiguration<OverrideCostAdjustment>
{
    public void Configure(EntityTypeBuilder<OverrideCostAdjustment> builder)
    {
        builder.ToTable("OverrideCostAdjustments");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.AmountUsd).HasPrecision(18, 2).HasColumnType("decimal(18,2)");
        builder.Property(a => a.Reason).HasMaxLength(500);

        // 1:1 with TenantFeatureOverride.
        // Note: Global query filter handles soft-delete exclusion from queries.
        builder.HasIndex(a => a.OverrideId).IsUnique();
        builder.HasIndex(a => a.IsDeleted);
    }
}
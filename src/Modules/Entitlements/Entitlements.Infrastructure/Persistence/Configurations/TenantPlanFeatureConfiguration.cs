
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantPlanFeature records.
/// </summary>
public class TenantPlanFeatureConfiguration : IEntityTypeConfiguration<TenantPlanFeature>
{
    public void Configure(EntityTypeBuilder<TenantPlanFeature> builder)
    {
        builder.ToTable("TenantPlanFeatures");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.Value).IsRequired().HasMaxLength(500);

        // Composite unique: one value per feature definition per plan
        builder.HasIndex(f => new { f.TenantPlanId, f.TenantFeatureDefinitionId }).IsUnique();
        builder.HasIndex(f => f.TenantPlanId);
        builder.HasIndex(f => f.TenantFeatureDefinitionId);
    }
}
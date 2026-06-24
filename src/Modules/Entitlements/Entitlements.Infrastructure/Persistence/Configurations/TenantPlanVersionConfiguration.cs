
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantPlanVersion records.
/// </summary>
public class TenantPlanVersionConfiguration : IEntityTypeConfiguration<TenantPlanVersion>
{
    public void Configure(EntityTypeBuilder<TenantPlanVersion> builder)
    {
        builder.ToTable("TenantPlanVersions");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.ChangeNotes).HasMaxLength(2000);
        builder.Property(v => v.FeatureValuesJson).HasMaxLength(4000).IsRequired();
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(20);

        // Composite unique: one version number per plan
        builder.HasIndex(v => new { v.TenantPlanId, v.VersionNumber }).IsUnique();
        builder.HasIndex(v => v.TenantPlanId);
        builder.HasIndex(v => v.Status);
        builder.HasIndex(v => v.IsDeleted);
    }
}
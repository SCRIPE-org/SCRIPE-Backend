
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for TenantFeatureDefinition records.
/// </summary>
public class TenantFeatureDefinitionConfiguration : IEntityTypeConfiguration<TenantFeatureDefinition>
{
    public void Configure(EntityTypeBuilder<TenantFeatureDefinition> builder)
    {
        builder.ToTable("TenantFeatureDefinitions");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.Key).IsRequired().HasMaxLength(200);
        builder.Property(f => f.DisplayNameEn).HasMaxLength(300);
        builder.Property(f => f.DisplayNameAr).HasMaxLength(300);
        builder.Property(f => f.DefaultValue).IsRequired().HasMaxLength(500);
        builder.Property(f => f.Category).HasMaxLength(100);
        builder.Property(f => f.Description).HasMaxLength(500);
        builder.Property(f => f.ValueType).HasConversion<string>().HasMaxLength(50);

        // Unique key per tenant
        builder.HasIndex(f => new { f.TenantId, f.Key }).IsUnique();
        builder.HasIndex(f => f.TenantId);
        builder.HasIndex(f => f.IsDeleted);

        builder
            .HasMany(f => f.PlanFeatures)
            .WithOne(pf => pf.TenantFeatureDefinition)
            .HasForeignKey(pf => pf.TenantFeatureDefinitionId)
            .OnDelete(DeleteBehavior.Restrict); // Block cascade — require explicit removal from plans
    }
}
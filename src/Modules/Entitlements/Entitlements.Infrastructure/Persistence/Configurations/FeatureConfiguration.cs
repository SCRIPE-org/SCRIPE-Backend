
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for Feature records.
/// </summary>
public class FeatureConfiguration : IEntityTypeConfiguration<Feature>
{
    public void Configure(EntityTypeBuilder<Feature> builder)
    {
        builder.ToTable("Features");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.Name).IsRequired().HasMaxLength(200);
        builder.Property(f => f.DisplayNameEn).HasMaxLength(300);
        builder.Property(f => f.DisplayNameAr).HasMaxLength(300);
        builder.Property(f => f.DefaultValue).IsRequired().HasMaxLength(500);
        builder.Property(f => f.Module).IsRequired().HasMaxLength(100);
        builder.Property(f => f.Description).HasMaxLength(500);
        builder.Property(f => f.Category).HasMaxLength(100);
        builder.Property(f => f.ValueType).HasConversion<string>().HasMaxLength(50);

        builder.HasIndex(f => f.Name).IsUnique();
        builder.HasIndex(f => f.Module);
        builder.HasIndex(f => f.IsDeleted);
        builder.HasIndex(f => f.Category);

        builder.Property(f => f.IsMarketingOnly).HasDefaultValue(false);

        builder
            .HasMany(f => f.EditionFeatures)
            .WithOne(ef => ef.Feature)
            .HasForeignKey(ef => ef.FeatureId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
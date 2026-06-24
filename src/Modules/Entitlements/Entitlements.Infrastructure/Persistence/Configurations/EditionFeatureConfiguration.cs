
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Entitlements.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for EditionFeature records.
/// </summary>
public class EditionFeatureConfiguration : IEntityTypeConfiguration<EditionFeature>
{
    public void Configure(EntityTypeBuilder<EditionFeature> builder)
    {
        builder.ToTable("EditionFeatures");
        builder.HasKey(ef => ef.Id);

        builder.Property(ef => ef.Value).IsRequired().HasMaxLength(500);
        builder.Property(ef => ef.DisplayLabelEn).HasMaxLength(500);
        builder.Property(ef => ef.DisplayLabelAr).HasMaxLength(500);
        builder.Property(ef => ef.IsHighlight).HasDefaultValue(false);
        builder.Property(ef => ef.HighlightOrder).HasDefaultValue(0);

        // One feature value per edition
        builder.HasIndex(ef => new { ef.EditionId, ef.FeatureId }).IsUnique();
        builder.HasIndex(ef => ef.EditionId);
        builder.HasIndex(ef => ef.FeatureId);
        builder.HasIndex(ef => ef.IsDeleted);
    }
}
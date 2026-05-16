using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AppCategory"/>.
/// Maps to "AppCategories" table with constraints: NameEn(100), NameAr(100),
/// Slug(100 unique), Icon(50), Description(500).
/// </summary>
public class AppCategoryConfiguration : IEntityTypeConfiguration<AppCategory>
{
    /// <summary>Configures the AppCategory table schema, constraints, and unique slug index.</summary>
    public void Configure(EntityTypeBuilder<AppCategory> builder)
    {
        builder.ToTable("AppCategories");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.NameEn).HasMaxLength(100).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Icon).HasMaxLength(50);
        builder.Property(x => x.Description).HasMaxLength(500);

        builder.HasIndex(x => x.Slug).IsUnique();
    }
}

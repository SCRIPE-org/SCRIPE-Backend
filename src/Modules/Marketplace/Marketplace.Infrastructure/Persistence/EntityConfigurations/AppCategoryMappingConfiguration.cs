using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AppCategoryMapping"/> (many-to-many join entity).
/// Maps to "AppCategoryMappings" table with cascade delete on both FKs
/// and a unique composite index on (AppListingId, AppCategoryId).
/// </summary>
public class AppCategoryMappingConfiguration : IEntityTypeConfiguration<AppCategoryMapping>
{
    /// <summary>Configures the join table schema, FK relationships, and composite unique index.</summary>
    public void Configure(EntityTypeBuilder<AppCategoryMapping> builder)
    {
        builder.ToTable("AppCategoryMappings");
        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.AppListing)
            .WithMany(x => x.CategoryMappings)
            .HasForeignKey(x => x.AppListingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.AppCategory)
            .WithMany(x => x.CategoryMappings)
            .HasForeignKey(x => x.AppCategoryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.AppListingId, x.AppCategoryId }).IsUnique();
    }
}

using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AppListing"/>.
/// Maps to "AppListings" table with constraints: Name(200), Tagline(500), Description(4000),
/// IconUrl(1000), Version(50), AverageRating precision(3,2), unique PluginId index,
/// and FK to DeveloperProfile with Restrict delete.
/// </summary>
public class AppListingConfiguration : IEntityTypeConfiguration<AppListing>
{
    /// <summary>Configures the AppListing table schema, constraints, indexes, and relationships.</summary>
    public void Configure(EntityTypeBuilder<AppListing> builder)
    {
        builder.ToTable("AppListings");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Tagline).HasMaxLength(500);
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.Property(x => x.IconUrl).HasMaxLength(1000);
        builder.Property(x => x.Version).HasMaxLength(50);
        
        builder.Property(x => x.AverageRating).HasPrecision(3, 2);

        builder.HasIndex(x => x.PluginId).IsUnique();

        builder.HasOne(x => x.DeveloperProfile)
            .WithMany(x => x.AppListings)
            .HasForeignKey(x => x.DeveloperProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

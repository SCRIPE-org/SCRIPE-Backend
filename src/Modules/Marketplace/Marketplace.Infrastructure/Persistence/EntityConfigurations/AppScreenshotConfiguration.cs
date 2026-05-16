using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AppScreenshot"/> (listing gallery images).
/// Maps to "AppScreenshots" table with: ImageUrl(1000 required), Caption(200),
/// and cascade delete FK to AppListing.
/// </summary>
public class AppScreenshotConfiguration : IEntityTypeConfiguration<AppScreenshot>
{
    /// <summary>Configures the AppScreenshot table schema, constraints, and FK relationship.</summary>
    public void Configure(EntityTypeBuilder<AppScreenshot> builder)
    {
        builder.ToTable("AppScreenshots");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ImageUrl).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Caption).HasMaxLength(200);

        builder.HasOne(x => x.AppListing)
            .WithMany(x => x.Screenshots)
            .HasForeignKey(x => x.AppListingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

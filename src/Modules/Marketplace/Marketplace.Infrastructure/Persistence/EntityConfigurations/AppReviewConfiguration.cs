using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AppReview"/> (user reviews on listings).
/// Maps to "AppReviews" table with: Title(200), Content(2000 required),
/// and cascade delete FK to AppListing.
/// </summary>
public class AppReviewConfiguration : IEntityTypeConfiguration<AppReview>
{
    /// <summary>Configures the AppReview table schema, constraints, and FK relationship.</summary>
    public void Configure(EntityTypeBuilder<AppReview> builder)
    {
        builder.ToTable("AppReviews");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title).HasMaxLength(200);
        builder.Property(x => x.Content).HasMaxLength(2000).IsRequired();

        builder.HasOne(x => x.AppListing)
            .WithMany(x => x.Reviews)
            .HasForeignKey(x => x.AppListingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AppSubmission"/> (developer app submission workflow).
/// Maps to "AppSubmissions" table with: Notes(2000), Status as string conversion(50),
/// and cascade delete FK to AppListing.
/// </summary>
public class AppSubmissionConfiguration : IEntityTypeConfiguration<AppSubmission>
{
    /// <summary>Configures the AppSubmission table schema, type conversions, and FK relationship.</summary>
    public void Configure(EntityTypeBuilder<AppSubmission> builder)
    {
        builder.ToTable("AppSubmissions");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);

        builder.HasOne(x => x.AppListing)
            .WithMany(x => x.Submissions)
            .HasForeignKey(x => x.AppListingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

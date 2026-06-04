using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AppInstallCount"/> (per-tenant install tracking).
/// Maps to "AppInstallCounts" table with cascade delete FK to AppListing.
/// </summary>
public class AppInstallCountConfiguration : IEntityTypeConfiguration<AppInstallCount>
{
    /// <summary>Configures the AppInstallCount table schema and FK relationship.</summary>
    public void Configure(EntityTypeBuilder<AppInstallCount> builder)
    {
        builder.ToTable("AppInstallCounts");
        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.AppListing)
            .WithMany(x => x.InstallCounts)
            .HasForeignKey(x => x.AppListingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

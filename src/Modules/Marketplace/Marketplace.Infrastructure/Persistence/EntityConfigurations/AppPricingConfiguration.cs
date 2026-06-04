using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AppPricing"/> (one-to-one with AppListing).
/// Maps to "AppPricings" table with: Model as string conversion(50), Price precision(18,4),
/// Currency(3), and cascade delete FK to AppListing.
/// </summary>
public class AppPricingConfiguration : IEntityTypeConfiguration<AppPricing>
{
    /// <summary>Configures the AppPricing table schema, type conversions, and FK relationship.</summary>
    public void Configure(EntityTypeBuilder<AppPricing> builder)
    {
        builder.ToTable("AppPricings");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Model).HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.Price).HasPrecision(18, 4);
        builder.Property(x => x.Currency).HasMaxLength(3);

        builder.HasOne(x => x.AppListing)
            .WithOne(x => x.Pricing)
            .HasForeignKey<AppPricing>(x => x.AppListingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

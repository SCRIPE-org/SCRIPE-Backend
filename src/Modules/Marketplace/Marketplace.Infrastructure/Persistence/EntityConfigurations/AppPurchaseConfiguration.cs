using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="AppPurchase"/> (tenant purchase records).
/// Maps to "AppPurchases" table with: AmountPaid precision(18,4), Currency(3),
/// Status(50), and Restrict delete FK to AppListing (preserves purchase history).
/// </summary>
public class AppPurchaseConfiguration : IEntityTypeConfiguration<AppPurchase>
{
    /// <summary>Configures the AppPurchase table schema, constraints, and FK relationship.</summary>
    public void Configure(EntityTypeBuilder<AppPurchase> builder)
    {
        builder.ToTable("AppPurchases");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.AmountPaid).HasPrecision(18, 4);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.Status).HasMaxLength(50);

        builder.HasOne(x => x.AppListing)
            .WithMany(x => x.Purchases)
            .HasForeignKey(x => x.AppListingId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="DeveloperPayout"/> (earnings disbursement records).
/// Maps to "DeveloperPayouts" table with: Amount precision(18,4), Currency(3),
/// Status as string conversion(50), StripeTransferId(100),
/// and Restrict delete FK to DeveloperProfile (preserves payout history).
/// </summary>
public class DeveloperPayoutConfiguration : IEntityTypeConfiguration<DeveloperPayout>
{
    /// <summary>Configures the DeveloperPayout table schema, constraints, and FK relationship.</summary>
    public void Configure(EntityTypeBuilder<DeveloperPayout> builder)
    {
        builder.ToTable("DeveloperPayouts");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Amount).HasPrecision(18, 4);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.StripeTransferId).HasMaxLength(100);

        builder.HasOne(x => x.DeveloperProfile)
            .WithMany(x => x.Payouts)
            .HasForeignKey(x => x.DeveloperProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

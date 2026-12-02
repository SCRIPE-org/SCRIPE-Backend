using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Marketplace.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="DeveloperPayout"/> (earnings disbursement records).
/// Maps to "DeveloperPayouts" table with: Amount precision(18,4), Currency(3),
/// Status as string conversion(50), StripeTransferId(100),
/// ConcurrencyStamp as an app-managed optimistic-concurrency token (closes the
/// Pending -> Processing double-claim race in ProcessPayoutCommandHandler),
/// and Restrict delete FK to DeveloperProfile (preserves payout history).
/// </summary>
public class DeveloperPayoutConfiguration : IEntityTypeConfiguration<DeveloperPayout>
{
    /// <summary>Configures the DeveloperPayout table schema, constraints, and FK relationship.</summary>
    public void Configure(EntityTypeBuilder<DeveloperPayout> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(x => x.Amount).HasPrecision(18, 4);
        builder.Property(x => x.GrossAmount).HasPrecision(18, 4);
        builder.Property(x => x.CommissionRate).HasPrecision(5, 4);
        builder.Property(x => x.CommissionAmount).HasPrecision(18, 4);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.StripeTransferId).HasMaxLength(100);
        builder.Property(x => x.ConcurrencyStamp).IsConcurrencyToken();

        // A developer can receive separate payouts per currency for the same period, but
        // the database must prevent concurrent batch instances from creating duplicates.
        builder
            .HasIndex(x => new
            {
                x.DeveloperProfileId,
                x.PeriodStart,
                x.PeriodEnd,
                x.Currency,
            })
            .IsUnique()
            .HasDatabaseName("IX_DeveloperPayouts_Profile_Period_Currency");

        builder
            .HasOne(x => x.DeveloperProfile)
            .WithMany(x => x.Payouts)
            .HasForeignKey(x => x.DeveloperProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

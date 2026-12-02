using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class CapacityLedgerEntryConfiguration : IEntityTypeConfiguration<CapacityLedgerEntry>
{
    /// <summary>
    /// Configures the database schema and indexes for <see cref="CapacityLedgerEntry"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="CapacityLedgerEntry"/>.</param>
    public void Configure(EntityTypeBuilder<CapacityLedgerEntry> builder)
    {
        builder.ToTable("CapacityLedgerEntries");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.ResourceId).IsRequired();
        builder
            .HasOne<SchedulableResource>()
            .WithMany()
            .HasForeignKey(e => e.ResourceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.ReservationId).IsRequired();
        builder
            .HasOne<Reservation>()
            .WithMany()
            .HasForeignKey(e => e.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.BookingHoldId).IsRequired(false);
        builder
            .HasOne<BookingHold>()
            .WithMany()
            .HasForeignKey(e => e.BookingHoldId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.BucketStartUtc).IsRequired();
        // Test/Security/Migration Matrix §5.4: (ResourceId, IntervalBucket, CreatedAtUtc) — this
        // module names the bucket column BucketStartUtc; CreatedAt comes from AuditableEntity.
        builder.HasIndex(e => new
        {
            e.ResourceId,
            e.BucketStartUtc,
            e.CreatedAt,
        });

        builder.Property(e => e.DeltaQuantity).IsRequired();
        builder.Property(e => e.Reason).IsRequired();
    }
}

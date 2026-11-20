using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class BookingHoldConfiguration : IEntityTypeConfiguration<BookingHold>
{
    /// <summary>
    /// Configures the database schema and indexes for <see cref="BookingHold"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="BookingHold"/>.</param>
    public void Configure(EntityTypeBuilder<BookingHold> builder)
    {
        builder.ToTable("BookingHolds");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.ReservationId).IsRequired();
        builder
            .HasOne<Reservation>()
            .WithMany()
            .HasForeignKey(e => e.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => e.ReservationId);

        // Nullable — T04's walk-in fast path creates a hold with no BookingRequest (T02 was
        // skipped). See BookingHold.BookingRequestId's doc comment.
        builder.Property(e => e.BookingRequestId).IsRequired(false);
        builder
            .HasOne<BookingRequest>()
            .WithMany()
            .HasForeignKey(e => e.BookingRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.IdempotencyKey).IsRequired().HasMaxLength(128);
        // Test/Security/Migration Matrix §5.4: BookingHold unique (TenantId, IdempotencyKey).
        builder.HasIndex(e => new { e.TenantId, e.IdempotencyKey }).IsUnique();

        builder.Property(e => e.Status).IsRequired();
        builder.Property(e => e.ExpiresAtUtc).IsRequired();
        // §5.4: (ExpiresAtUtc, Status) — the (future) hold-expiry job's sweep index.
        builder.HasIndex(e => new { e.ExpiresAtUtc, e.Status });
    }
}

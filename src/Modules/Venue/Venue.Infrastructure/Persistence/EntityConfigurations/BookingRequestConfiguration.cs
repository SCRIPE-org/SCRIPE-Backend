using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class BookingRequestConfiguration : IEntityTypeConfiguration<BookingRequest>
{
    /// <summary>
    /// Configures the database schema and indexes for <see cref="BookingRequest"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="BookingRequest"/>.</param>
    public void Configure(EntityTypeBuilder<BookingRequest> builder)
    {
        builder.ToTable("BookingRequests");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.ReservationId).IsRequired();
        // Same-module FK to Reservation, no navigation in either direction — Reservation is the
        // lifecycle owner; BookingRequest is a narrow satellite (Decision Register, 2026-08-07).
        builder
            .HasOne<Reservation>()
            .WithMany()
            .HasForeignKey(e => e.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => e.ReservationId);
    }
}

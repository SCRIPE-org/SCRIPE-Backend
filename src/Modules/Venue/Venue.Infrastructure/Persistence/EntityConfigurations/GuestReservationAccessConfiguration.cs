using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Entity Framework Core configuration for the <see cref="GuestReservationAccess"/> entity.
/// </summary>
public class GuestReservationAccessConfiguration : IEntityTypeConfiguration<GuestReservationAccess>
{
    /// <summary>
    /// Configures the database schema, indexes, and concurrency token for <see cref="GuestReservationAccess"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="GuestReservationAccess"/>.</param>
    public void Configure(EntityTypeBuilder<GuestReservationAccess> builder)
    {
        builder.ToTable("GuestReservationAccesses");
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

        // Opaque 64-char hex SHA-256 hash. Unique across all guest accesses.
        builder.Property(e => e.TokenHash).IsRequired().HasMaxLength(64);
        builder.HasIndex(e => e.TokenHash).IsUnique();

        builder.HasIndex(e => new { e.TenantId, e.ReservationId });

        builder.Property(e => e.ExpiresAtUtc).IsRequired();
        builder.HasIndex(e => new { e.ExpiresAtUtc, e.IsRevoked });

        builder.Property(e => e.AllowedActions).IsRequired().HasMaxLength(256);
        builder.Property(e => e.RevokedReason).HasMaxLength(500);
    }
}

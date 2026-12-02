using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class BookingStatusHistoryConfiguration : IEntityTypeConfiguration<BookingStatusHistory>
{
    /// <summary>
    /// Configures the database schema and indexes for <see cref="BookingStatusHistory"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="BookingStatusHistory"/>.</param>
    public void Configure(EntityTypeBuilder<BookingStatusHistory> builder)
    {
        builder.ToTable("BookingStatusHistories");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.ReservationId).IsRequired();
        builder
            .HasOne<Reservation>()
            .WithMany()
            .HasForeignKey(e => e.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.ReservationId, e.CreatedAt });

        builder.Property(e => e.FromStatus).IsRequired(false);
        builder.Property(e => e.ToStatus).IsRequired();
        builder.Property(e => e.TransitionCode).IsRequired().HasMaxLength(10);
        builder.Property(e => e.ActorId).IsRequired(false);
        builder.Property(e => e.ActorType).HasMaxLength(20).IsRequired(false);
        builder.Property(e => e.GuestAccessId).IsRequired(false);
        builder.Property(e => e.Reason).HasMaxLength(1000);
        builder.Property(e => e.CorrelationId).IsRequired();
    }
}

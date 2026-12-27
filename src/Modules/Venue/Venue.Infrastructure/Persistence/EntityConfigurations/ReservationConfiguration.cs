using Core.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    /// <summary>
    /// Configures the database schema and indexes for <see cref="Reservation"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="Reservation"/>.</param>
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("Reservations");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.ReservationNumber).IsRequired().HasMaxLength(50);
        // Test/Security/Migration Matrix §5.4: Reservation unique (TenantId, ReservationNumber).
        builder.HasIndex(e => new { e.TenantId, e.ReservationNumber }).IsUnique();

        builder.Property(e => e.Status).IsRequired();
        builder.HasIndex(e => new { e.TenantId, e.Status });

        builder.Property(e => e.ResourceId).IsRequired();
        // Same-module FK to SchedulableResource, no navigation in either direction (matches
        // AvailabilityCalendarConfiguration's own precedent for this exact resource reference).
        builder
            .HasOne<SchedulableResource>()
            .WithMany()
            .HasForeignKey(e => e.ResourceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.RequestedStartUtc).IsRequired();
        builder.Property(e => e.RequestedEndUtc).IsRequired();
        // The ConflictEvaluator "active allocations" query filters by ResourceId + overlap.
        builder.HasIndex(e => new
        {
            e.ResourceId,
            e.Status,
            e.RequestedStartUtc,
            e.RequestedEndUtc,
        });

        builder.Property(e => e.Quantity).IsRequired();

        // Contact ids are cross-module (Contacts) references — indexed for lookup, never FK'd
        // (AGENTS.md §6.1: no cross-module EF navigation/FK).
        builder.Property(e => e.CustomerContactId).IsRequired();
        builder.HasIndex(e => e.CustomerContactId);
        builder.Property(e => e.BookerContactId).IsRequired();
        builder.Property(e => e.PayerContactId).IsRequired();

        // Deliberately unwired D-23 slot — cross-module CatalogPricing id, no FK, nullable.
        builder.Property(e => e.PriceSnapshotId).IsRequired(false);

        builder
            .Property(e => e.SettlementMode)
            .IsRequired()
            .HasDefaultValue(CommercialSettlementMode.NativeFinance);
        builder
            .Property(e => e.ExternalSettlementStatus)
            .IsRequired()
            .HasDefaultValue(ExternalSettlementStatus.NotApplicable);
        builder.Property(e => e.ExternalSettlementReference).HasMaxLength(200);
        builder.Property(e => e.ExternalSettlementConfirmedAtUtc).IsRequired(false);
        builder.Property(e => e.ExternalSettlementConfirmedByActorId).IsRequired(false);
    }
}

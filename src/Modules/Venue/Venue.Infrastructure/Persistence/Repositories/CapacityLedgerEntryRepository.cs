using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.CapacityLedgerEntry;

/// <summary>CapacityLedgerEntry repository implementation. Append-only.</summary>
public class CapacityLedgerEntryRepository
    : Repository<Entity, Guid>,
        ICapacityLedgerEntryRepository
{
    /// <summary>Initializes a new instance of the <see cref="CapacityLedgerEntryRepository"/> class.</summary>
    public CapacityLedgerEntryRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Entity>> GetAllocationEntriesByReservationIdAsync(
        Guid reservationId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e =>
                e.ReservationId == reservationId
                && e.Reason == CapacityLedgerEntryReason.HoldCreated
                && e.DeltaQuantity > 0
            )
            .OrderBy(e => e.ResourceId)
            .ThenBy(e => e.BucketStartUtc)
            .ThenBy(e => e.Id)
            .ToListAsync(ct);

    // IgnoreQueryFilters: the hold-expiry background job runs with no ambient tenant, so the
    // ordinary ambient-filtered accessors would silently see nothing for a real tenant — R-04 /
    // SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-4 (WebhookRetryJob precedent).
    /// <inheritdoc />
    public async Task<IReadOnlyList<Entity>> GetByBookingHoldIdIgnoreFiltersAsync(
        Guid tenantId,
        Guid bookingHoldId,
        CancellationToken ct = default
    ) =>
        await AsNoTrackingIgnoreFilters()
            .Where(e =>
                e.TenantId == tenantId
                && e.BookingHoldId == bookingHoldId
                && e.Reason == CapacityLedgerEntryReason.HoldCreated
            )
            .ToListAsync(ct);
}

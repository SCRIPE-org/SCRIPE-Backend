using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.CapacityLedgerEntry;

/// <summary>CapacityLedgerEntry repository interface. Append-only — no update/delete surface beyond the inherited generic one.</summary>
/// <summary>
/// Represents the ICapacityLedgerEntryRepository type.
/// </summary>
public interface ICapacityLedgerEntryRepository : IRepository<Entity, Guid>
{
    /// <summary>
    /// The positive <see cref="CapacityLedgerEntryReason.HoldCreated"/> entries that established a
    /// reservation's allocation. Request-scoped lifecycle commands use this ambient-tenant-filtered
    /// read as the authoritative list of bucket deltas to reverse on terminal operational actions.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetAllocationEntriesByReservationIdAsync(
        Guid reservationId,
        CancellationToken ct = default
    );

    /// <summary>
    /// The <see cref="CapacityLedgerEntryReason.HoldCreated"/> entries a specific
    /// <see cref="Entities.BookingHold"/> wrote at acquisition time — the authoritative record of
    /// exactly which <c>(ResourceId, BucketStartUtc, DeltaQuantity)</c> triples the hold-expiry job
    /// must reverse. Bypasses the ambient tenant filter (R-04: no ambient tenant in a background
    /// job); the explicit <paramref name="tenantId"/> predicate scopes the result correctly.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByBookingHoldIdIgnoreFiltersAsync(
        Guid tenantId,
        Guid bookingHoldId,
        CancellationToken ct = default
    );
}

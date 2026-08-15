using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.CapacityLedgerEntry;

/// <summary>CapacityLedgerEntry repository interface. Append-only — no update/delete surface beyond the inherited generic one.</summary>
public interface ICapacityLedgerEntryRepository : IRepository<Entity, Guid>
{
    /// <summary>
    /// The <see cref="CapacityLedgerEntryReason.HoldCreated"/> entries a specific
    /// <see cref="Entities.BookingHold"/> wrote at acquisition time — the authoritative record of
    /// exactly which <c>(ResourceId, BucketStartUtc, DeltaQuantity)</c> triples the hold-expiry job
    /// must reverse. Bypasses the ambient tenant filter (R-04: no ambient tenant in a background
    /// job); the explicit <paramref name="tenantId"/> predicate scopes the result correctly.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByBookingHoldIdIgnoreFiltersAsync(
        Guid tenantId, Guid bookingHoldId, CancellationToken ct = default);
}

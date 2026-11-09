using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.BookingStatusHistory;

/// <summary>BookingStatusHistory repository interface. Append-only — no update/delete surface beyond the inherited generic one.</summary>
/// <summary>
/// Represents the IBookingStatusHistoryRepository type.
/// </summary>
public interface IBookingStatusHistoryRepository : IRepository<Entity, Guid>
{
    /// <summary>
    /// The append-only lifecycle rows for one reservation, in deterministic chronological order.
    /// This is request-scoped and therefore intentionally uses the ambient tenant filter; a
    /// reservation id from another tenant returns an empty collection.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByReservationIdAsync(
        Guid reservationId,
        CancellationToken ct = default
    );

    /// <summary>
    /// VEN-11B.2. Counts transitions of <paramref name="transitionCode"/> for one tenant in the
    /// half-open window <c>[fromUtc, toUtc)</c> — the source of truth for periodic quota usage.
    ///
    /// The history row is counted rather than the reservation's current status because usage is
    /// CONSUMPTIVE (2026-08-27 decision): a booking confirmed and later cancelled keeps its T06 row
    /// and keeps consuming the month's allowance, so a status-based count would silently return the
    /// quota on cancellation.
    ///
    /// Bypasses the ambient tenant filter and takes <paramref name="tenantId"/> explicitly: the only
    /// caller is a background job with no ambient tenant, where the filtered accessors would collapse
    /// to <c>TenantId == null</c> and count nothing for every real tenant (R-04).
    /// </summary>
    Task<int> CountTransitionsForTenantAsync(
        Guid tenantId,
        string transitionCode,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// Tenants with any booking lifecycle activity — half of the reconciliation sweep's work list.
    /// Discovery is deliberately not limited to the current period or to T06: a tenant whose most
    /// recent confirmation was last month must still be swept this month so its authoritative
    /// <c>Used = 0</c> can roll the period forward. Filter-bypassing for the same reason as above.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetDistinctTenantIdsWithActivityAsync(CancellationToken ct = default);
}

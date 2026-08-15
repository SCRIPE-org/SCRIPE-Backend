using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.Reservation;

/// <summary>Reservation repository interface.</summary>
public interface IReservationRepository : IRepository<Entity, Guid>
{
    /// <summary>True when <paramref name="reservationNumber"/> is already used by a non-deleted reservation for the tenant (ambient query filter scopes this).</summary>
    Task<bool> ReservationNumberExistsAsync(string reservationNumber, CancellationToken ct = default);

    /// <summary>
    /// Reservations currently holding capacity (<see cref="ReservationStatus.Held"/>) against
    /// <paramref name="resourceId"/> whose <c>[RequestedStartUtc, RequestedEndUtc)</c> overlaps
    /// <c>[startUtc, endUtc)</c> — the "active allocations" input to <c>ConflictEvaluator.Evaluate</c>.
    /// Only <see cref="ReservationStatus.Held"/> is queried today because <see cref="ReservationStatus.Confirmed"/>
    /// and <see cref="ReservationStatus.CheckedIn"/> (the other two capacity-holding states per
    /// D-01) have no reachable transition in this work package; extend this predicate when T06/T09 ship.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetActiveAllocationsOverlappingAsync(
        Guid resourceId, DateTime startUtc, DateTime endUtc, CancellationToken ct = default);

    /// <summary>
    /// T08's Reservation-level CAS transition, driven by the hold-expiry job:
    /// <c>UPDATE ... SET Status = Expired WHERE Id=@reservationId AND TenantId=@tenantId AND
    /// Status = Held</c>. Bypasses the ambient tenant filter (R-04). Returns 0 when the reservation
    /// is no longer <see cref="ReservationStatus.Held"/> — today that is unreachable (no other
    /// command transitions away from <see cref="ReservationStatus.Held"/> yet) since the caller
    /// only reaches this after winning the owning <see cref="Entities.BookingHold"/>'s own CAS
    /// (D-24: the hold's status transition is the true linearization point), but the guard is kept
    /// so a future Confirm/Cancel command can never have its transition silently overwritten by a
    /// late-running expiry job.
    /// </summary>
    Task<int> TryExpireHeldReservationAsync(Guid tenantId, Guid reservationId, CancellationToken ct = default);

    /// <summary>Paged reservations, optionally scoped to one resource (the natural filter — a reservation always books exactly one resource).</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, Guid? resourceId = null, CancellationToken ct = default);
}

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
}

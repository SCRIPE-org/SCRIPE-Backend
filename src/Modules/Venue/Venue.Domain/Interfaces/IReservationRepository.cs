using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.Reservation;

/// <summary>A bounded operations-calendar row composed entirely from RSB-owned persistence.</summary>
/// <summary>
/// Represents the OperationsCalendarAllocation type.
/// </summary>
public sealed record OperationsCalendarAllocation(Entity Reservation, DateTime? HoldExpiresAtUtc);

/// <summary>Bounded result; truncation is explicit so an operations UI never mistakes a partial day for truth.</summary>
/// <summary>
/// Represents the OperationsCalendarAllocationPage type.
/// </summary>
public sealed record OperationsCalendarAllocationPage(
    IReadOnlyList<OperationsCalendarAllocation> Items,
    bool IsTruncated
);

/// <summary>Reservation repository interface.</summary>
/// <summary>
/// Represents the IReservationRepository type.
/// </summary>
public interface IReservationRepository : IRepository<Entity, Guid>
{
    /// <summary>True when <paramref name="reservationNumber"/> is already used by a non-deleted reservation for the tenant (ambient query filter scopes this).</summary>
    Task<bool> ReservationNumberExistsAsync(
        string reservationNumber,
        CancellationToken ct = default
    );

    /// <summary>
    /// Reservations currently holding capacity against <paramref name="resourceId"/> whose
    /// <c>[RequestedStartUtc, RequestedEndUtc)</c> overlaps <c>[startUtc, endUtc)</c> — the
    /// "active allocations" input to <c>ConflictEvaluator.Evaluate</c>.
    ///
    /// The capacity-holding states are exactly the three Decision Register D-01 names:
    /// <see cref="ReservationStatus.Held"/>, <see cref="ReservationStatus.Confirmed"/> and
    /// <see cref="ReservationStatus.CheckedIn"/> (VEN-11A.1 — previously only the first).
    ///
    /// This predicate is where the capacity limit is enforced, and the only place: the evaluation it
    /// feeds is the decision, while <c>ResourceCapacityBucket</c> is an atomic counter with a
    /// non-negative floor and no upper bound (the bound is <c>CapacityPolicy.MaxConcurrentUsage</c>,
    /// on a different table, which a CHECK constraint cannot reach). A capacity-holding state left
    /// out here is therefore a booking the evaluator cannot see, and a second booking will be allowed
    /// over the top of it.
    ///
    /// The three states are listed explicitly rather than expressed as "not terminal": the states
    /// that must NOT appear include <see cref="ReservationStatus.Draft"/> and
    /// <see cref="ReservationStatus.Requested"/> — both non-terminal — and admitting those would let
    /// a customer exhaust a resource merely by opening booking forms.
    /// <see cref="ReservationStatus.PendingApproval"/> is excluded for the same reason it is not in
    /// D-01's list: an override awaiting a decision has not been granted the resource.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetActiveAllocationsOverlappingAsync(
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    );

    /// <summary>Transfer variant of the active-allocation read. The reservation being moved is
    /// excluded from its prospective target evaluation while it still occupies its source.</summary>
    Task<IReadOnlyList<Entity>> GetActiveAllocationsOverlappingAsync(
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        Guid excludedReservationId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Capacity-occupying reservations for a finite resource set and half-open UTC interval.
    /// Held rows are returned only while their Active hold has not reached its server expiry;
    /// Confirmed and CheckedIn rows occupy independently of the converted hold satellite.
    /// The implementation reads at most <paramref name="maxBlocks"/> rows and reports truncation.
    /// </summary>
    Task<OperationsCalendarAllocationPage> GetOperationsCalendarAllocationsAsync(
        IReadOnlyCollection<Guid> resourceIds,
        DateTime fromUtc,
        DateTime toUtc,
        DateTime asOfUtc,
        int maxBlocks,
        CancellationToken ct = default
    );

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
    Task<int> TryExpireHeldReservationAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct = default
    );

    /// <summary>
    /// VEN-05: the guarded forward lifecycle transition —
    /// <c>UPDATE ... SET Status = @to WHERE Id = @reservationId AND Status = @from</c>, returning
    /// rows affected. Zero means the reservation was no longer in <paramref name="from"/> when the
    /// write landed, i.e. a concurrent command moved it first; the caller must treat that as a lost
    /// race and abandon its transaction rather than overwrite the winner.
    ///
    /// This exists because checking <c>reservation.Status</c> in memory and later assigning a new
    /// one is a read-then-write with no interlock: two concurrent <c>CreateHoldCommand</c>s for the
    /// same reservation both pass the eligibility check and both assign, producing two active holds
    /// against one reservation. The status predicate in the WHERE clause is what makes exactly one
    /// of them win.
    ///
    /// Unlike <see cref="TryExpireHeldReservationAsync"/> — which serves a background job that runs
    /// with no ambient tenant and therefore must bypass the query filter and re-assert TenantId
    /// itself — this method is called from ordinary request-scoped command handlers, so it runs
    /// through the ambient tenant filter and takes no tenantId parameter. The tenant fence stays
    /// where the architecture puts it.
    /// </summary>
    Task<int> TryTransitionStatusAsync(
        Guid reservationId,
        ReservationStatus from,
        ReservationStatus to,
        CancellationToken ct = default
    );

    /// <summary>
    /// Binds the opaque CatalogPricing snapshot id exactly once while the reservation remains
    /// Held. This is deliberately a separate guarded persistence primitive: a normal tracked
    /// assignment would allow a racing confirmation or stale request to overwrite a snapshot
    /// after the commercial fact has become immutable.
    /// </summary>
    Task<int> TryBindPriceSnapshotAsync(
        Guid reservationId,
        Guid priceSnapshotId,
        CancellationToken ct = default
    );

    /// <summary>
    /// T14/T15's guarded, status-preserving allocation mutation. The expected source allocation is
    /// part of the SQL predicate, so two concurrent moves of a Confirmed reservation cannot both
    /// succeed merely because its status stays Confirmed.
    /// </summary>
    Task<int> TryUpdateConfirmedAllocationAsync(
        Guid reservationId,
        Guid expectedResourceId,
        DateTime expectedStartUtc,
        DateTime expectedEndUtc,
        Guid targetResourceId,
        DateTime targetStartUtc,
        DateTime targetEndUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// T14/T15's commercial companion to the allocation CAS. It atomically changes the current
    /// opaque snapshot reference only while the expected allocation and prior snapshot still win,
    /// preventing a stale commercial change from overwriting a concurrent move.
    /// </summary>
    Task<int> TryUpdateConfirmedAllocationAndPriceSnapshotAsync(
        Guid reservationId,
        Guid expectedResourceId,
        DateTime expectedStartUtc,
        DateTime expectedEndUtc,
        Guid expectedPriceSnapshotId,
        Guid targetResourceId,
        DateTime targetStartUtc,
        DateTime targetEndUtc,
        Guid targetPriceSnapshotId,
        CancellationToken ct = default
    );

    /// <summary>Paged reservations, optionally scoped to one resource or customer.</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        IReadOnlyCollection<Guid>? allowedResourceIds = null,
        Guid? customerPartyId = null,
        CancellationToken ct = default
    );
}

using System.Collections.Frozen;

namespace ResourceSchedulingBooking.Domain.Entities;

/// <summary>
/// VEN-05. The single source of truth for which <see cref="ReservationStatus"/> transitions are
/// legal, transcribed from Decision Register D-01 (rows T01-T17 and the terminal/reversible/
/// semi-terminal summary).
///
/// Before this, legality lived as prose in doc comments and as scattered <c>if</c> statements in
/// three command handlers — <c>RequestBookingCommandHandler</c> checked <c>Status != Draft</c>,
/// <c>CreateHoldCommandHandler</c> checked <c>Status is not (Draft or Requested)</c>, and nothing
/// checked anything else. Any transition nobody had written an <c>if</c> for was permitted, because
/// <see cref="Reservation.Status"/> was a public setter. Centralising the matrix means a new command
/// inherits every rule instead of restating the two its author happened to remember.
///
/// Deliberately a static lookup rather than a state-machine library or a per-state class hierarchy:
/// the entire behaviour is "given two states, is this edge in the graph", the graph is fixed at
/// compile time, and D-01 already expresses it as a table. A framework would add indirection between
/// the register and the code without adding a single decision the table does not already make.
///
/// <see cref="FrozenDictionary{TKey, TValue}"/>/<see cref="FrozenSet{T}"/> because this is built once
/// and then read on every lifecycle command for the life of the process — the exact allocation-free,
/// read-optimised case they exist for.
/// </summary>
public static class ReservationLifecycle
{
    /// <summary>
    /// Outbound edges per state. Terminal states map to an empty set rather than being absent, so
    /// "no transitions out of here" is a stated fact rather than a lookup miss.
    ///
    /// T14 (<c>RescheduleReservationCommand</c>) and T15 (<c>ChangeReservationResourceCommand</c>)
    /// are absent by decision: D-01 lists both as <c>Confirmed -> Confirmed</c>, but neither changes
    /// the status — they mutate the interval or the resource. Modelling them as transitions would
    /// mean the guard permits a status-preserving "transition", which would let a genuine
    /// double-confirm bug pass as a legal edge. They remain ordinary data mutations that write their
    /// own <see cref="BookingStatusHistory"/> row without passing through
    /// <see cref="Reservation.TransitionTo"/>.
    /// </summary>
    private static readonly FrozenDictionary<ReservationStatus, FrozenSet<ReservationStatus>> AllowedTransitions =
        new Dictionary<ReservationStatus, FrozenSet<ReservationStatus>>
        {
            // T02 Requested · T04 Held (walk-in fast path) · T13 Cancelled
            [ReservationStatus.Draft] = FrozenSet.ToFrozenSet(
            [
                ReservationStatus.Requested,
                ReservationStatus.Held,
                ReservationStatus.Cancelled,
            ]),

            // T03 Held · T07 Rejected · T13 Cancelled
            [ReservationStatus.Requested] = FrozenSet.ToFrozenSet(
            [
                ReservationStatus.Held,
                ReservationStatus.Rejected,
                ReservationStatus.Cancelled,
            ]),

            // T05 PendingApproval · T06 Confirmed · T07 Rejected · T08 Expired · T13 Cancelled
            [ReservationStatus.Held] = FrozenSet.ToFrozenSet(
            [
                ReservationStatus.PendingApproval,
                ReservationStatus.Confirmed,
                ReservationStatus.Rejected,
                ReservationStatus.Expired,
                ReservationStatus.Cancelled,
            ]),

            // T06 Confirmed · T07 Rejected · T13 Cancelled
            [ReservationStatus.PendingApproval] = FrozenSet.ToFrozenSet(
            [
                ReservationStatus.Confirmed,
                ReservationStatus.Rejected,
                ReservationStatus.Cancelled,
            ]),

            // T09 CheckedIn · T11 PartiallyFulfilled · T12 NoShow · T13 Cancelled.
            // Never back to Held or PendingApproval — D-01 footnote 1.
            [ReservationStatus.Confirmed] = FrozenSet.ToFrozenSet(
            [
                ReservationStatus.CheckedIn,
                ReservationStatus.PartiallyFulfilled,
                ReservationStatus.NoShow,
                ReservationStatus.Cancelled,
            ]),

            // T10 Completed · T11 PartiallyFulfilled · T17 Cancelled.
            // The Cancelled edge is T17 only — the separately-authorized administrative correction.
            // The 2026-07-27 amendment removed the generic CheckedIn -> Cancelled, so a routine
            // T13 cancel must never reach here; enforcing that distinction is the command's job
            // (permission + mandatory reason), since the matrix can only say the edge exists.
            [ReservationStatus.CheckedIn] = FrozenSet.ToFrozenSet(
            [
                ReservationStatus.Completed,
                ReservationStatus.PartiallyFulfilled,
                ReservationStatus.Cancelled,
            ]),

            // T16 only — D-01 footnote 3. Semi-terminal: a no-show is correctable to CheckedIn on
            // late arrival (EC-030) and nothing else.
            [ReservationStatus.NoShow] = FrozenSet.ToFrozenSet([ReservationStatus.CheckedIn]),

            // Terminal — D-01: "Terminal states: Rejected, Expired, Cancelled, Completed,
            // PartiallyFulfilled."
            [ReservationStatus.Completed] = FrozenSet<ReservationStatus>.Empty,
            [ReservationStatus.PartiallyFulfilled] = FrozenSet<ReservationStatus>.Empty,
            [ReservationStatus.Cancelled] = FrozenSet<ReservationStatus>.Empty,
            [ReservationStatus.Rejected] = FrozenSet<ReservationStatus>.Empty,
            [ReservationStatus.Expired] = FrozenSet<ReservationStatus>.Empty,
        }.ToFrozenDictionary();

    /// <summary>
    /// The states reachable in one transition from <paramref name="from"/>; empty for a terminal
    /// state. Throws for a status with no entry, which can only mean a value was added to
    /// <see cref="ReservationStatus"/> without deciding its outbound edges — failing loudly is the
    /// point, since returning empty would silently make the new state terminal.
    /// </summary>
    public static IReadOnlySet<ReservationStatus> AllowedFrom(ReservationStatus from) =>
        AllowedTransitions.TryGetValue(from, out var allowed)
            ? allowed
            : throw new ArgumentOutOfRangeException(
                nameof(from),
                from,
                $"{nameof(ReservationStatus)}.{from} has no entry in the lifecycle matrix. Add its " +
                $"allowed transitions to {nameof(ReservationLifecycle)} per Decision Register D-01.");

    /// <summary>True when <paramref name="from"/> -&gt; <paramref name="to"/> is a legal transition.</summary>
    public static bool IsAllowed(ReservationStatus from, ReservationStatus to) =>
        AllowedFrom(from).Contains(to);

    /// <summary>
    /// True when no transition leads out of <paramref name="status"/>. Derived from the matrix rather
    /// than restated as a second list — two hand-maintained lists of terminal states is precisely how
    /// they drift apart.
    /// </summary>
    public static bool IsTerminal(ReservationStatus status) => AllowedFrom(status).Count == 0;
}

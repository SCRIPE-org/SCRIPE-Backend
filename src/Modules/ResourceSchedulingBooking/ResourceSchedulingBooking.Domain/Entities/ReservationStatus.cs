namespace ResourceSchedulingBooking.Domain.Entities;

/// <summary>
/// The full 12-state Reservation lifecycle (Decision Register D-01, reconciled from three
/// conflicting blueprint sources). This work package (Slice B) only drives
/// <see cref="Draft"/> → <see cref="Requested"/> → <see cref="Held"/> (transitions T01-T04).
/// The remaining states are declared now — not left for a later enum-widening migration — so
/// <see cref="Reservation"/> is structurally complete for whoever builds Confirm/Cancel/Reject/
/// Expire/CheckIn/Complete/NoShow next (T05-T17). Explicit integer values per architecture rule
/// BE-026; this enum is append-only — never renumber or remove a value.
/// </summary>
public enum ReservationStatus
{
    /// <summary>T01. Created by <c>CreateBookingDraftCommand</c>. Tenant/resource/party resolved, nothing binding yet.</summary>
    Draft = 0,

    /// <summary>T02. Set by <c>RequestBookingCommand</c>. Resource + interval + party formally requested.</summary>
    Requested = 1,

    /// <summary>T03/T04. Set by <c>CreateHoldCommand</c>. Atomic allocation committed; capacity-holding state.</summary>
    Held = 2,

    /// <summary>T05 (future). System-set when an approval policy matches (override/discount/exception).</summary>
    PendingApproval = 3,

    /// <summary>T06 (future). Set by <c>ConfirmReservationCommand</c>; immutable PriceSnapshot written. Capacity-holding state.</summary>
    Confirmed = 4,

    /// <summary>T09 (future). Set by <c>CheckInReservationCommand</c>. Capacity-holding state.</summary>
    CheckedIn = 5,

    /// <summary>T10 (future). Set by <c>CompleteReservationCommand</c>. Terminal.</summary>
    Completed = 6,

    /// <summary>T11 (future). Set by <c>CompleteReservationCommand(partial)</c>; incident reference required. Terminal.</summary>
    PartiallyFulfilled = 7,

    /// <summary>T13/T17 (future). Set by <c>CancelReservationCommand</c> or the separately-authorized post-check-in variant. Terminal.</summary>
    Cancelled = 8,

    /// <summary>T07 (future). Set by <c>RejectBookingCommand</c>; reason required. Terminal.</summary>
    Rejected = 9,

    /// <summary>T08 (future). Set by the hold-expiry background job under a CAS/status guard. Terminal.</summary>
    Expired = 10,

    /// <summary>T12 (future). Set by <c>MarkNoShowCommand</c> after the no-show cut-off. Correctable via T16 only.</summary>
    NoShow = 11,
}

namespace ResourceSchedulingBooking.Domain.Entities;

/// <summary>
/// Why a <see cref="CapacityLedgerEntry"/> was appended. Values are explicit because persisted
/// integer meanings must remain stable as later lifecycle work adds new reasons (BE-026).
/// </summary>
public enum CapacityLedgerEntryReason
{
    /// <summary>T03/T04 — CreateHoldCommand committed a new allocation.</summary>
    HoldCreated = 0,

    /// <summary>(Future — T08.) Hold expired without conversion; capacity released.</summary>
    HoldExpired = 1,

    /// <summary>(Future.) Hold explicitly released before expiry; capacity returned.</summary>
    HoldReleased = 2,

    /// <summary>
    /// VEN-11A.2 (T06). The hold converted into a Confirmed reservation. Written with a delta of
    /// zero: confirmation does not change how much capacity is consumed, it changes what backs the
    /// consumption — the allocation stops being hold-backed and becomes confirmation-backed. The
    /// entry exists so the ledger can answer why a hold went inactive without a matching release.
    /// </summary>
    HoldConverted = 3,

    /// <summary>T10. A CheckedIn reservation completed and returned its allocation.</summary>
    ReservationCompleted = 4,

    /// <summary>T12. A Confirmed reservation was marked NoShow and returned its allocation.</summary>
    ReservationMarkedNoShow = 5,

    /// <summary>T13. An eligible reservation was cancelled and returned capacity.</summary>
    ReservationCancelled = 6,

    /// <summary>T14. Source-release and target-acquisition evidence for a confirmed reschedule.</summary>
    ReservationRescheduled = 7,

    /// <summary>T15. Source-release and target-acquisition evidence for a confirmed resource change.</summary>
    ReservationResourceChanged = 8,
}

namespace ResourceSchedulingBooking.Domain.Entities;

/// <summary>
/// Why a <see cref="CapacityLedgerEntry"/> was appended. Only <see cref="HoldCreated"/> is
/// written by this work package (T03/T04); the remaining values are declared here rather than
/// left for the next work package to insert mid-sequence, since adding a new explicit-value enum
/// member later is always additive and safe, but renumbering an existing one is not. Explicit
/// integer values per architecture rule BE-026.
/// </summary>
public enum CapacityLedgerEntryReason
{
    /// <summary>T03/T04 — CreateHoldCommand committed a new allocation.</summary>
    HoldCreated = 0,

    /// <summary>(Future — T08.) Hold expired without conversion; capacity released.</summary>
    HoldExpired = 1,

    /// <summary>(Future.) Hold explicitly released before expiry; capacity returned.</summary>
    HoldReleased = 2,
}

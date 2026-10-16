namespace Venue.Domain.Entities;

/// <summary>
/// Owned value object: the booking slot policy for a schedulable resource.
/// Defines slot duration, allowed start increment / grid, and optional timezone.
/// When configured on a resource, all booking operations (draft creation, holds, confirmation,
/// reschedule, resource change, availability search) must strictly align with this policy.
/// </summary>
// ARCH-EXEMPT: Owned value object configured via OwnsOne (NOT AuditableEntity)
/// <summary>
/// Represents the BookingSlotPolicy type.
/// </summary>
public class BookingSlotPolicy
{
    /// <summary>Slot duration in minutes (e.g. 60).</summary>
    public int SlotDurationMinutes { get; set; } = 60;

    /// <summary>Allowed start increment / slot grid in minutes (e.g. 60).</summary>
    public int StartIncrementMinutes { get; set; } = 60;

    /// <summary>
    /// Validated IANA timezone id the slot grid is anchored to.
    /// If null, falls back to the resource's active availability calendar or operating policy.
    /// </summary>
    public string? TimeZoneId { get; set; }

    /// <summary>
    /// True when bookings are strictly locked to a single slot duration (e.g. exactly 60 minutes).
    /// False when multi-slot bookings (consecutive multiples of SlotDurationMinutes) are allowed.
    /// Defaults to false (Release 1 common case: fixed single slot).
    /// </summary>
    public bool AllowMultiSlot { get; set; } = false;
}

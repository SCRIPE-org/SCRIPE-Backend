namespace Venue.Domain.Interfaces;

/// <summary>
/// Truthful, read-only operational attention signal categories computed from scheduling persistence.
/// </summary>
public enum VenueAttentionSignalKind
{
    /// <summary>Published schedulable resource has no usable base availability calendar.</summary>
    PublishedResourceWithoutUsableBaseCalendar = 1,

    /// <summary>Hard operational blackout overlaps an active reservation allocation.</summary>
    HardBlackoutOverlapsLiveAllocation = 2,

    /// <summary>Hard maintenance block overlaps an active reservation allocation.</summary>
    HardMaintenanceBlockOverlapsLiveAllocation = 3,
}

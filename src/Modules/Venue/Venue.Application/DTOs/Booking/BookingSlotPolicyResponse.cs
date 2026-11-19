namespace Venue.Application.DTOs;

/// <summary>
/// Read model representing the effective slot policy configured for a bookable resource.
/// </summary>
/// <param name="SlotDurationMinutes">Duration of a single bookable slot in minutes.</param>
/// <param name="StartIncrementMinutes">Allowed increment in minutes between consecutive slot start times.</param>
/// <param name="TimeZoneId">Time-zone identifier governing slot boundaries.</param>
/// <param name="AllowMultiSlot">Whether customers may book multiple contiguous slots in one reservation.</param>
public sealed record BookingSlotPolicyResponse(
    int SlotDurationMinutes,
    int StartIncrementMinutes,
    string? TimeZoneId,
    bool AllowMultiSlot
);

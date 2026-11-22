namespace Venue.Application.DTOs;

/// <summary>
/// Input parameters defining resource slot duration, start increments, time zone, and multi-slot booking support.
/// </summary>
/// <param name="SlotDurationMinutes">Duration of a single bookable slot in minutes.</param>
/// <param name="StartIncrementMinutes">Allowed increment in minutes between consecutive slot start times.</param>
/// <param name="TimeZoneId">Optional IANA or Windows time-zone identifier governing slot boundaries.</param>
/// <param name="AllowMultiSlot">Whether customers may book multiple contiguous slots in one reservation.</param>
public sealed record BookingSlotPolicyInput(
    int SlotDurationMinutes,
    int StartIncrementMinutes,
    string? TimeZoneId = null,
    bool AllowMultiSlot = false
);

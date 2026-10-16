namespace Venue.Application.DTOs;

/// <summary>Response DTO for one weekly recurring opening window under an AvailabilityCalendar.</summary>
/// <summary>
/// Represents the AvailabilityWindowResponse type.
/// </summary>
public sealed record AvailabilityWindowResponse(
    string Id,
    DayOfWeek DayOfWeek,
    TimeOnly StartLocal,
    TimeOnly EndLocal,
    int? CapacityOverride
);

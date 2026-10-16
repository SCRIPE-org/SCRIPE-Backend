using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Response DTO for availabilityCalendar list (GET list). Windows are omitted — fetch by ID for the full weekly pattern.</summary>
/// <summary>
/// Represents the AvailabilityCalendarListResponse type.
/// </summary>
public sealed record AvailabilityCalendarListResponse(
    string Id,
    string ResourceId,
    string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    AvailabilityCalendarStatus Status,
    DateTime CreatedAt
);

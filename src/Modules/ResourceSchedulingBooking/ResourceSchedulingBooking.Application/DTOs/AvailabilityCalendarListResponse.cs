using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Response DTO for availabilityCalendar list (GET list). Windows are omitted — fetch by ID for the full weekly pattern.</summary>
public sealed record AvailabilityCalendarListResponse(
    string Id,
    string ResourceId,
    string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    AvailabilityCalendarStatus Status,
    DateTime CreatedAt
);

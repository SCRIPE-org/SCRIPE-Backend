using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Response DTO for availabilityCalendar details (GET by ID), including its weekly windows.</summary>
/// <summary>
/// Represents the AvailabilityCalendarResponse type.
/// </summary>
public sealed record AvailabilityCalendarResponse(
    string Id,
    string ResourceId,
    string TimeZoneId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    AvailabilityCalendarStatus Status,
    IReadOnlyList<AvailabilityWindowResponse> Windows,
    long Version,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

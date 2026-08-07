using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Response DTO for availabilityException details (GET by ID).</summary>
public sealed record AvailabilityExceptionResponse(
    string Id,
    string ResourceId,
    DateTime StartUtc,
    DateTime EndUtc,
    string TimeZoneId,
    AvailabilityExceptionMode Mode,
    string Reason,
    int Priority,
    AvailabilityExceptionSource Source,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

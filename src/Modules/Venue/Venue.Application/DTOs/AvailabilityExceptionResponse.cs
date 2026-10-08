using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Response DTO for availabilityException details (GET by ID).</summary>
/// <summary>
/// Represents the AvailabilityExceptionResponse type.
/// </summary>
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

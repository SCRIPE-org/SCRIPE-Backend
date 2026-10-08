using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Response DTO for reservation list (GET list). Party ids are omitted — fetch by ID for the full booking detail.</summary>
/// <summary>
/// Represents the ReservationListResponse type.
/// </summary>
public sealed record ReservationListResponse(
    string Id,
    string ReservationNumber,
    ReservationStatus Status,
    string ResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity,
    DateTime CreatedAt
);

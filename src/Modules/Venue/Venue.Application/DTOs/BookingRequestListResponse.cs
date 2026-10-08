namespace Venue.Application.DTOs;

/// <summary>Response DTO for bookingRequest list (GET list).</summary>
/// <summary>
/// Represents the BookingRequestListResponse type.
/// </summary>
public sealed record BookingRequestListResponse(
    string Id,
    string ReservationId,
    DateTime CreatedAt
);

namespace Venue.Application.DTOs;

/// <summary>Response DTO for bookingRequest details (GET by ID).</summary>
/// <summary>
/// Represents the BookingRequestResponse type.
/// </summary>
public sealed record BookingRequestResponse(
    string Id,
    string ReservationId,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

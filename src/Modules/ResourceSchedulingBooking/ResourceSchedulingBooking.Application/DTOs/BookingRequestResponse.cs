namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Response DTO for bookingRequest details (GET by ID).</summary>
public sealed record BookingRequestResponse(
    string Id,
    string ReservationId,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

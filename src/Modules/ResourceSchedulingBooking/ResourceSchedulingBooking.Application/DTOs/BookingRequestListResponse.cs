namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Response DTO for bookingRequest list (GET list).</summary>
public sealed record BookingRequestListResponse(
    string Id,
    string ReservationId,
    DateTime CreatedAt
);

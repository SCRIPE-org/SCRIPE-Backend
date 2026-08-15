using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Response DTO for bookingHold list (GET list).</summary>
public sealed record BookingHoldListResponse(
    string Id,
    string ReservationId,
    BookingHoldStatus Status,
    DateTime ExpiresAtUtc,
    DateTime CreatedAt
);

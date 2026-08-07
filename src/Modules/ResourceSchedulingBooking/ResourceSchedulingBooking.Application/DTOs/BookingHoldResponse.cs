using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Response DTO for bookingHold details (GET by ID).</summary>
public sealed record BookingHoldResponse(
    string Id,
    string ReservationId,
    string? BookingRequestId,
    string IdempotencyKey,
    BookingHoldStatus Status,
    DateTime ExpiresAtUtc,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

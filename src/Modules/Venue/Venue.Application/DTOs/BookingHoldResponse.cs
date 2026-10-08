using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Response DTO for bookingHold details (GET by ID).</summary>
/// <summary>
/// Represents the BookingHoldResponse type.
/// </summary>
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

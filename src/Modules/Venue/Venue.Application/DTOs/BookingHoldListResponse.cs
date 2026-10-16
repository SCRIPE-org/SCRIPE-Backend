using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Response DTO for bookingHold list (GET list).</summary>
/// <summary>
/// Represents the BookingHoldListResponse type.
/// </summary>
public sealed record BookingHoldListResponse(
    string Id,
    string ReservationId,
    BookingHoldStatus Status,
    DateTime ExpiresAtUtc,
    DateTime CreatedAt
);

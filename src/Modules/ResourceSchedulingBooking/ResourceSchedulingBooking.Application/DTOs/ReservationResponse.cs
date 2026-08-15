using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>
/// Response DTO for reservation details (GET by ID). Customer/booker/payer are cross-module Party
/// ids (Semantic Separations §4.1) — encrypted like any other id-shaped field, never resolved to
/// a Party's name/details here (that is a Party Kernel read, out of this endpoint's scope).
/// </summary>
public sealed record ReservationResponse(
    string Id,
    string ReservationNumber,
    ReservationStatus Status,
    string ResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity,
    string CustomerPartyId,
    string BookerPartyId,
    string PayerPartyId,
    string? PriceSnapshotId,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

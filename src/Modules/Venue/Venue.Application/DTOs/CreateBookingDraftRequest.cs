using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for creating a booking draft (T01) — the entry point of a Reservation's lifecycle.</summary>
/// <summary>
/// Represents the CreateBookingDraftRequest type.
/// </summary>
public sealed record CreateBookingDraftRequest(
    [Required] string ResourceId,
    [Required] string CustomerPartyId,
    string? BookerPartyId,
    string? PayerPartyId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity
);

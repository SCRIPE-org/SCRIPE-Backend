using System.ComponentModel.DataAnnotations;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Request DTO for creating a booking draft (T01) — the entry point of a Reservation's lifecycle.</summary>
public sealed record CreateBookingDraftRequest(
    [Required] string ResourceId,
    [Required] string CustomerPartyId,
    string? BookerPartyId,
    string? PayerPartyId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity
);

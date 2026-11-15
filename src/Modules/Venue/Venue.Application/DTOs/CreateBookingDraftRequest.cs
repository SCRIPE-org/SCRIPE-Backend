using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for T01 reservation draft creation.</summary>
public sealed record CreateBookingDraftRequest(
    [Required] string ResourceId,
    [Required] string CustomerPartyId,
    string? BookerPartyId,
    string? PayerPartyId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity
);

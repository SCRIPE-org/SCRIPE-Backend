using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for T01; the optional key preserves legacy clients while enabling durable replay for keyed callers.</summary>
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
    int Quantity,
    string? IdempotencyKey = null
);

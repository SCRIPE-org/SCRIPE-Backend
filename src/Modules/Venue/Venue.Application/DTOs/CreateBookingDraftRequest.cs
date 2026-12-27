using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for T01 reservation draft creation.</summary>
public sealed record CreateBookingDraftRequest(
    [Required] string ResourceId,
    [Required] string CustomerContactId,
    string? BookerContactId,
    string? PayerContactId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity
);

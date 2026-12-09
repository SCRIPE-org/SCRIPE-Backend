using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>
/// Request DTO for confirming an externally settled reservation with an explicit external reference.
/// </summary>
public sealed record ConfirmReservationExternalSettlementRequest(
    [Required, MaxLength(200)] string ExternalSettlementReference,
    [MaxLength(500)] string? Notes = null
);

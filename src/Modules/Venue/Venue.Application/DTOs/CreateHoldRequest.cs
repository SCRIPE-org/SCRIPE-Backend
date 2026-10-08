using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for creating a booking hold (T03/T04) — atomically allocates capacity and a quota slot.</summary>
/// <summary>
/// Represents the CreateHoldRequest type.
/// </summary>
public sealed record CreateHoldRequest(
    [Required] string ReservationId,
    [Required] string IdempotencyKey
);

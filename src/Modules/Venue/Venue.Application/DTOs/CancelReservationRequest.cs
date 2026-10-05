using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

public sealed record CancelReservationRequest(
    [Required] string IdempotencyKey,
    [Required, MaxLength(1000)] string Reason);

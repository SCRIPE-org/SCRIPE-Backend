using System.ComponentModel.DataAnnotations;

namespace ResourceSchedulingBooking.Application.DTOs;

public sealed record CancelReservationRequest(
    [property: Required] string IdempotencyKey,
    [property: Required, MaxLength(1000)] string Reason);

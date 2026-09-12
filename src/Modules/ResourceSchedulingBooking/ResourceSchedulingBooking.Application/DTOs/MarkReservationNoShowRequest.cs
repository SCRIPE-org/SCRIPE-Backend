using System.ComponentModel.DataAnnotations;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Request body for T12. A no-show is an operator assertion and always requires a reason.</summary>
public sealed record MarkReservationNoShowRequest(
    [Required] string IdempotencyKey,
    [Required, MaxLength(1000)] string Reason
);

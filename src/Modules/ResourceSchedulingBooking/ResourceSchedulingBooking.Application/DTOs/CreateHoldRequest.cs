using System.ComponentModel.DataAnnotations;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Request DTO for creating a booking hold (T03/T04) — atomically allocates capacity and a quota slot.</summary>
public sealed record CreateHoldRequest(
    [Required] string ReservationId,
    [Required] string IdempotencyKey
);

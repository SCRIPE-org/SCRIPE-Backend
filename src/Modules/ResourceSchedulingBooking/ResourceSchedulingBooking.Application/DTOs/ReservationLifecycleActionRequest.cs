using System.ComponentModel.DataAnnotations;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Request body shared by the T09 check-in and T10 completion actions.</summary>
public sealed record ReservationLifecycleActionRequest(
    [Required] string IdempotencyKey
);

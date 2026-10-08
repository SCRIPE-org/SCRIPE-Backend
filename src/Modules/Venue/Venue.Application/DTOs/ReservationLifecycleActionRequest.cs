using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>Request body shared by the T09 check-in and T10 completion actions.</summary>
/// <summary>
/// Represents the ReservationLifecycleActionRequest type.
/// </summary>
public sealed record ReservationLifecycleActionRequest(
    [Required] string IdempotencyKey
);

using System.ComponentModel.DataAnnotations;

namespace Venue.Application.DTOs;

/// <summary>Request DTO for formally submitting a booking draft as a request (T02).</summary>
/// <summary>
/// Represents the RequestBookingRequest type.
/// </summary>
public sealed record RequestBookingRequest(
    [Required] string ReservationId
);

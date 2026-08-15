using System.ComponentModel.DataAnnotations;

namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Request DTO for formally submitting a booking draft as a request (T02).</summary>
public sealed record RequestBookingRequest(
    [Required] string ReservationId
);

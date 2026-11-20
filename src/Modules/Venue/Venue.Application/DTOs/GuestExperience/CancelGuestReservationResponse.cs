namespace Venue.Application.DTOs;

/// <summary>
/// Response returned upon successful guest cancellation.
/// </summary>
public sealed record CancelGuestReservationResponse(string ReservationNumber, string Status);

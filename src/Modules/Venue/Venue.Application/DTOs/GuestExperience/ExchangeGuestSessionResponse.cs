namespace Venue.Application.DTOs;

/// <summary>
/// Response returned upon successful token exchange.
/// Contains the session token, expiry timestamp, and the pre-loaded reservation view.
/// </summary>
public sealed record ExchangeGuestSessionResponse(
    string GuestSessionToken,
    DateTime ExpiresAtUtc,
    GuestReservationResponse Reservation
);

namespace Venue.Application.Services;

/// <summary>
/// Parsed session claims extracted from an authenticated guest session token.
/// </summary>
/// <param name="GuestAccessId">Unique identifier of the guest reservation access grant.</param>
/// <param name="TenantId">Tenant identifier owning the reservation.</param>
/// <param name="ReservationId">Reservation identifier bound to the session.</param>
/// <param name="ExpiresAtUtc">UTC expiration timestamp of the guest session.</param>
public sealed record GuestSessionData(
    Guid GuestAccessId,
    Guid TenantId,
    Guid ReservationId,
    DateTime ExpiresAtUtc
);

namespace Venue.Application.DTOs;

/// <summary>
/// Request payload to exchange a fragment bearer token for a scoped guest session.
/// </summary>
public sealed record ExchangeGuestSessionRequest(string Token);

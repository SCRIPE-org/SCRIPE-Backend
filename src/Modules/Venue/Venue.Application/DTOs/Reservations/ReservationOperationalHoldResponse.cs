namespace Venue.Application.DTOs;

/// <summary>
/// A currently live active hold. Technical idempotency data is not exposed.
/// </summary>
/// <param name="Id">Encrypted hold identifier.</param>
/// <param name="ExpiresAtUtc">UTC timestamp when the active hold expires.</param>
public sealed record ReservationOperationalHoldResponse(string Id, DateTime ExpiresAtUtc);

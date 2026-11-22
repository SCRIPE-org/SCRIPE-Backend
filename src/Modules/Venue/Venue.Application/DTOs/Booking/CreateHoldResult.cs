namespace Venue.Application.Commands;

/// <summary>
/// Result of a successful <see cref="CreateHoldCommand"/>.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the held reservation.</param>
/// <param name="BookingHoldId">Encrypted identifier of the created hold record.</param>
/// <param name="ExpiresAtUtc">UTC timestamp when the temporary capacity hold expires.</param>
public sealed record CreateHoldResult(
    string ReservationId,
    string BookingHoldId,
    DateTime ExpiresAtUtc
);

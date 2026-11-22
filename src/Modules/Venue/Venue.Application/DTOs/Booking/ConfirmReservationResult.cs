namespace Venue.Application.Commands;

/// <summary>
/// Result of a successful <see cref="ConfirmReservationCommand"/>.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the confirmed reservation.</param>
/// <param name="BookingHoldId">Encrypted identifier of the converted booking hold.</param>
public sealed record ConfirmReservationResult(string ReservationId, string BookingHoldId);

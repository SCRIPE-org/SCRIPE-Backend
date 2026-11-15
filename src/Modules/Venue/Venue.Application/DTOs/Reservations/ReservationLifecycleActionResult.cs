namespace Venue.Application.Commands;

/// <summary>
/// Result shared by the narrow live-operation lifecycle actions. Both fields are deliberately
/// transport-safe: the reservation id remains encrypted and <paramref name="Status"/> is the
/// canonical <see cref="Venue.Domain.Entities.ReservationStatus"/> name.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the updated reservation.</param>
/// <param name="Status">Canonical <see cref="Venue.Domain.Entities.ReservationStatus"/> name after transition.</param>
public sealed record ReservationLifecycleActionResult(string ReservationId, string Status);

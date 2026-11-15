namespace Venue.Application.DTOs;

/// <summary>
/// Request payload to cancel a reservation from the guest experience channel.
/// </summary>
public sealed record CancelGuestReservationRequest(string? Reason);

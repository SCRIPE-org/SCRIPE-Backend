namespace API.Controllers.Venue;

/// <summary>
/// Request payload for self-service guest reservation cancellation.
/// </summary>
/// <param name="Reason">Optional free-text explanation entered by the guest.</param>
/// <param name="CancellationCode">Optional structured cancellation reason code.</param>
public sealed record GuestCancelBookingApiRequest(string? Reason, string? CancellationCode = null);

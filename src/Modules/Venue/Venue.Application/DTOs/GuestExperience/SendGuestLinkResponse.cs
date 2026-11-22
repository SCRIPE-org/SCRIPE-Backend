namespace Venue.Application.DTOs;

/// <summary>
/// Operator response when dispatching a guest link.
/// </summary>
public sealed record SendGuestLinkResponse(bool Sent, string? Recipient);

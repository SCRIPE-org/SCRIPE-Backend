namespace Venue.Application.DTOs;

/// <summary>
/// Operator request to send/resend a guest link via communication channels.
/// </summary>
public sealed record SendGuestLinkRequest(string? RecipientEmail);

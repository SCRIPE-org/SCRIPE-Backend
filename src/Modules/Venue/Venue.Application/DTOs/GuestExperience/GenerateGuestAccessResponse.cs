namespace Venue.Application.DTOs;

/// <summary>
/// Operator response when generating a secure guest reservation link.
/// </summary>
public sealed record GenerateGuestAccessResponse(string GuestAccessLink, DateTime ExpiresAtUtc);

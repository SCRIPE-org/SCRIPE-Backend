namespace Venue.Application.Queries;

/// <summary>
/// Status of guest access for an operator inspecting a reservation.
/// </summary>
public sealed record GuestAccessStatusResponse(
    bool HasActiveLink,
    DateTime? ExpiresAtUtc,
    DateTime? LastAccessedAtUtc,
    int AccessCount,
    bool IsRevoked
);

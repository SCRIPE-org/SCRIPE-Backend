namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Response DTO for a security log entry (self-service view)
/// </summary>
public sealed record SecurityLogEntry(
    string EventType,
    string? Details,
    string? IpAddress,
    string? UserAgent,
    DateTime Timestamp
);

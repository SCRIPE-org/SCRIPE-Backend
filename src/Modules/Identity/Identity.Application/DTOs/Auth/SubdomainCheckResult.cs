namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Result of subdomain availability check.
/// </summary>
/// <param name="Available">True if the requested subdomain is available; otherwise false.</param>
/// <param name="Suggestion">Suggested alternative when the subdomain is taken (e.g., "acme-1", "acme-team"). Null when available.</param>
/// <param name="Reason">Reason the subdomain is unavailable: "taken", "reserved", "invalid_format". Null when available.</param>
public sealed record SubdomainCheckResult(
    bool Available,
    string? Suggestion,
    string? Reason
);

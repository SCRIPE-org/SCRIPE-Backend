namespace Identity.Application.DTOs.IdentityProvider;

/// <summary>
/// Result of testing an Identity Provider's connection (metadata discovery).
/// </summary>
public sealed record TestConnectionResult(
    bool IsSuccess,
    string Message,
    string? DiscoveredIssuer,
    List<string>? DiscoveredEndpoints
);

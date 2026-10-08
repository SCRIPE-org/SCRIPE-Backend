namespace Integrations.Application.DTOs;

/// <summary>
/// Represents the ApiKeyActivityEntry type.
/// </summary>
public sealed record ApiKeyActivityEntry(
    string Id,
    string Endpoint,
    string Method,
    int StatusCode,
    int ResponseTimeMs,
    string? IpAddress,
    DateTime RequestedAt
);

namespace Integrations.Application.DTOs;

public sealed record ApiKeyActivityEntry(
    string Id,
    string Endpoint,
    string Method,
    int StatusCode,
    int ResponseTimeMs,
    string? IpAddress,
    DateTime RequestedAt
);

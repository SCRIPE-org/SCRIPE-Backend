namespace Integrations.Application.DTOs;

public sealed record ApiKeyActivityEntry(
    Guid Id,
    string Endpoint,
    string Method,
    int StatusCode,
    int ResponseTimeMs,
    string? IpAddress,
    DateTime RequestedAt
);

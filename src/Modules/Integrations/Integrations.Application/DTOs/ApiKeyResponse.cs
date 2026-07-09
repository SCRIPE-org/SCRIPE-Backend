namespace Integrations.Application.DTOs;

public sealed record ApiKeyResponse(
    string Id,
    string Name,
    string Prefix,
    string Scopes,
    DateTime? ExpiresAt,
    DateTime? RevokedAt,
    bool IsActive,
    DateTime CreatedAt
);

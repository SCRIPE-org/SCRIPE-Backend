namespace Integrations.Application.DTOs;

public sealed record ApiKeyResponse(
    Guid Id,
    string Name,
    string Prefix,
    string Scopes,
    DateTime? ExpiresAt,
    DateTime? RevokedAt,
    bool IsActive,
    DateTime CreatedAt
);

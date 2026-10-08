namespace Integrations.Application.DTOs;

/// <summary>
/// Represents the ApiKeyResponse type.
/// </summary>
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

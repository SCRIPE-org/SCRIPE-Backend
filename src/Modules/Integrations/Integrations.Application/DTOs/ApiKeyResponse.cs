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
    DateTime CreatedAt,
    string? Description = null,
    DateTime? LastUsedAt = null,
    Integrations.Domain.Entities.ApiKeyEnvironment Environment =
        Integrations.Domain.Entities.ApiKeyEnvironment.Production,
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? OwnerUserId = null,
    string? OwnerName = null,
    string? OwnerEmail = null,
    string? OwnerInitials = null
);

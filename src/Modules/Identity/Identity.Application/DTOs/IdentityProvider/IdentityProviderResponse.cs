namespace Identity.Application.DTOs.IdentityProvider;

/// <summary>
/// Response DTO for identity provider details (GET by ID)
/// </summary>
public sealed record IdentityProviderResponse(
    string Id,
    string Name,
    string Slug,
    string Protocol,
    string? TenantId,
    string? Authority,
    string? ClientId,
    bool HasClientSecret,
    string? Scopes,
    string? RedirectUri,
    string? ClaimMappingJson,
    bool EnabledForAdmins,
    bool EnabledForUsers,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int DisplayOrder,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

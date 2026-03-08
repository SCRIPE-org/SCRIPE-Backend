namespace Identity.Application.DTOs.OAuthApplication;

/// <summary>
/// Response DTO for OAuth application details (GET by ID)
/// </summary>
public sealed record OAuthApplicationResponse(
    string Id,
    string DisplayName,
    string Protocol,
    string? SamlSpEntityId,
    string? SamlAcsUrl,
    string? SamlSpCertificate,
    string ClientId,
    bool HasClientSecret,
    string ClientType,
    string RedirectUrisJson,
    string PostLogoutRedirectUrisJson,
    string AllowedScopes,
    string AllowedGrantTypes,
    string? TenantId,
    bool RequireConsent,
    bool RequirePkce,
    string? LogoUri,
    string? Description,
    int AccessTokenLifetimeMinutes,
    int RefreshTokenLifetimeDays,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

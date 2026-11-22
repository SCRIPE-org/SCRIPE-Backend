namespace Identity.Application.DTOs.OAuthApplication;

/// <summary>
/// Request body for creating an OAuth application
/// </summary>
public sealed record CreateOAuthApplicationRequest(
    string DisplayName,
    string? Protocol,
    string? SamlSpEntityId,
    string? SamlAcsUrl,
    string? SamlSpCertificate,
    string? ClientType,
    string? RedirectUrisJson,
    string? PostLogoutRedirectUrisJson,
    string? AllowedScopes,
    string? AllowedGrantTypes,
    bool? RequireConsent,
    bool? RequirePkce,
    string? LogoUri,
    string? Description,
    int? AccessTokenLifetimeMinutes,
    int? RefreshTokenLifetimeDays
);

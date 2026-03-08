namespace Identity.Application.DTOs.OAuthApplication;

/// <summary>
/// Request body for creating an OAuth application
/// </summary>
public sealed record CreateOAuthApplicationRequest(
    string DisplayName,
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

/// <summary>
/// Request body for updating an OAuth application
/// </summary>
public sealed record UpdateOAuthApplicationRequest(
    string? DisplayName = null,
    string? RedirectUrisJson = null,
    string? PostLogoutRedirectUrisJson = null,
    string? AllowedScopes = null,
    string? AllowedGrantTypes = null,
    bool? RequireConsent = null,
    bool? RequirePkce = null,
    string? LogoUri = null,
    string? Description = null,
    int? AccessTokenLifetimeMinutes = null,
    int? RefreshTokenLifetimeDays = null
);

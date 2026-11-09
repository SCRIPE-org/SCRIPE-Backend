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

/// <summary>
/// Request body for updating an OAuth application
/// </summary>
public sealed record UpdateOAuthApplicationRequest(
    string? DisplayName = null,
    string? Protocol = null,
    string? SamlSpEntityId = null,
    string? SamlAcsUrl = null,
    string? SamlSpCertificate = null,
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
)
{
    public byte[]? RowVersion { get; set; }
}

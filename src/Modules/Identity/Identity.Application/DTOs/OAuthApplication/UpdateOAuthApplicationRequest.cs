namespace Identity.Application.DTOs.OAuthApplication;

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
    /// <summary>Gets or sets the optimistic concurrency token for concurrent update protection.</summary>
    public byte[]? RowVersion { get; set; }
}

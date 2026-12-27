namespace Identity.Application.DTOs.IdentityProvider;

/// <summary>
/// Request body for updating an identity provider
/// </summary>
public sealed record UpdateIdentityProviderRequest(
    string? Name = null,
    string? Slug = null,
    string? Protocol = null,
    string? Authority = null,
    string? AuthorizationEndpoint = null,
    string? TokenEndpoint = null,
    string? UserInformationEndpoint = null,
    string? ClientId = null,
    string? ClientSecret = null,
    string? Scopes = null,
    string? RedirectUri = null,
    string? SamlIdpEntityId = null,
    string? SamlSsoUrl = null,
    string? SamlCertificate = null,
    string? ClaimMappingJson = null,
    bool? EnabledForOperationalUsers = null,
    bool? EnabledForCustomerAccounts = null,
    string? IconUrl = null,
    string? ButtonColor = null,
    string? ButtonLabel = null,
    int? DisplayOrder = null,
    bool? IsActive = null,
    bool? TrustIdpMfa = null
)
{
    /// <summary>Gets or sets the optimistic concurrency token for concurrent update protection.</summary>
    public byte[]? RowVersion { get; set; }
}

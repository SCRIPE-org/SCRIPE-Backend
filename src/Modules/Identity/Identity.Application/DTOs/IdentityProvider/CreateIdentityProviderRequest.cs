namespace Identity.Application.DTOs.IdentityProvider;

/// <summary>
/// Request body for creating an identity provider
/// </summary>
public sealed record CreateIdentityProviderRequest(
    string Name,
    string Slug,
    string? Protocol,
    string? Authority,
    string? AuthorizationEndpoint,
    string? TokenEndpoint,
    string? UserInformationEndpoint,
    string? ClientId,
    string? ClientSecret,
    string? Scopes,
    string? RedirectUri,
    string? SamlIdpEntityId,
    string? SamlSsoUrl,
    string? SamlCertificate,
    string? ClaimMappingJson,
    bool EnabledForOperationalUsers,
    bool EnabledForCustomerAccounts,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int DisplayOrder = 0,
    bool? IsActive = null,
    bool? TrustIdpMfa = null
);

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
    bool EnabledForAdmins,
    bool EnabledForUsers,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int DisplayOrder = 0
);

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
    bool? EnabledForAdmins = null,
    bool? EnabledForUsers = null,
    string? IconUrl = null,
    string? ButtonColor = null,
    string? ButtonLabel = null,
    int? DisplayOrder = null
)
{
    public byte[]? RowVersion { get; set; }
}

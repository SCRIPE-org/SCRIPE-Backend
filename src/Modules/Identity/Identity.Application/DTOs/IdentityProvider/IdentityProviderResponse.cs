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
    string? AuthorizationEndpoint,
    string? TokenEndpoint,
    string? UserInformationEndpoint,
    string? ClientId,
    bool HasClientSecret,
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
    int DisplayOrder,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    bool TrustIdpMfa = false,
    byte[]? RowVersion = null
);

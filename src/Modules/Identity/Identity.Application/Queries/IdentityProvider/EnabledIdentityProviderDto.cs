namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Public (pre-login) projection of an enabled identity provider. Never carries secrets.
/// </summary>
/// <param name="Id">Encrypted identity provider id.</param>
/// <param name="Name">Provider display name.</param>
/// <param name="Slug">URL-safe provider slug.</param>
/// <param name="Protocol">oidc | oauth2 | saml.</param>
/// <param name="IconUrl">Resolved download-session icon URL.</param>
/// <param name="ButtonColor">Login button CSS color.</param>
/// <param name="ButtonLabel">Login button label.</param>
/// <param name="DisplayOrder">Sort order on the login page.</param>
/// <param name="IsActive">Always true for this projection (inactive providers are never listed).</param>
/// <param name="TrustIdpMfa">Whether SCRIPE trusts this provider's MFA (skips the local 2FA prompt).</param>
/// <param name="Scope">"Global" for platform-wide providers, "Organization" for tenant-owned providers.</param>
public sealed record EnabledIdentityProviderDto(
    string Id,
    string Name,
    string Slug,
    string Protocol,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int DisplayOrder,
    bool IsActive = true,
    bool TrustIdpMfa = false,
    string Scope = "Global"
);

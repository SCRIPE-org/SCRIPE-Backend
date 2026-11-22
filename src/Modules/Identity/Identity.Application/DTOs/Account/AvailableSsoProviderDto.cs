namespace Identity.Application.DTOs.Account;

/// <summary>
/// A real, database-backed enterprise SSO provider the signed-in administrator may link to their account.
/// Platform admins see active global admin-enabled providers; tenant admins see their tenant's providers plus
/// inherited global providers according to the tenant's <c>identityProviderMode</c>.
/// </summary>
/// <param name="EncryptedId">Encrypted identity provider id (pass to <c>initiate-link</c>).</param>
/// <param name="Name">Display name.</param>
/// <param name="Slug">URL-safe slug.</param>
/// <param name="Protocol">oidc | oauth2 | saml.</param>
/// <param name="Scope">"Global" for platform-wide providers, "Organization" for tenant-owned providers.</param>
/// <param name="IconUrl">Resolved (session) icon URL, if any.</param>
/// <param name="ButtonColor">Button CSS color.</param>
/// <param name="ButtonLabel">Button label.</param>
/// <param name="DisplayOrder">Sort order.</param>
/// <param name="IsLinked">Whether this administrator already linked this provider.</param>
/// <param name="LinkedEmail">Email reported by the provider at link time.</param>
/// <param name="LinkedAtUtc">When the link was established (UTC).</param>
public sealed record AvailableSsoProviderDto(
    string EncryptedId,
    string Name,
    string Slug,
    string Protocol,
    string Scope,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int DisplayOrder,
    bool IsLinked = false,
    string? LinkedEmail = null,
    DateTime? LinkedAtUtc = null,
    Guid? ExternalLoginId = null
);

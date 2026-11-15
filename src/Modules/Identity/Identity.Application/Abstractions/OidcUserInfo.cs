namespace Identity.Application.Abstractions;

/// <summary>
/// Information about a user obtained from an external OIDC provider.
/// </summary>
public class OidcUserInfo
{
    /// <summary>
    /// The user's unique identifier at the provider (the "sub" claim).
    /// </summary>
    public required string Subject { get; init; }

    /// <summary>
    /// The user's email address.
    /// </summary>
    public string? Email { get; init; }

    /// <summary>
    /// The user's display name.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// The provider name (slug) that authenticated this user.
    /// </summary>
    public required string ProviderName { get; init; }

    /// <summary>
    /// The IdentityProvider configuration ID used.
    /// </summary>
    public required Guid IdentityProviderId { get; init; }

    /// <summary>
    /// The tenant that registered this Identity Provider, or null for a system-wide
    /// (platform-managed) provider. Used to scope account auto-linking to the
    /// registering tenant — a tenant-registered custom IdP must never resolve to an
    /// account outside its own tenant. See SCRIPE_System_Recovery_Master_Ledger.md SF-1.
    /// </summary>
    public Guid? TenantId { get; init; }
}

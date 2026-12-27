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

    /// <summary>
    /// <c>true</c> only when the IdP asserted the email is verified (<c>email_verified</c> / Entra <c>xms_edov</c> /
    /// GitHub verified primary email). Unverified emails must never be used to auto-link an existing account.
    /// </summary>
    public bool EmailVerified { get; init; }

    /// <summary>
    /// <c>true</c> when the ID token proves multi-factor authentication
    /// (<c>amr</c> contains <c>mfa</c>/<c>hwk</c>/<c>otp</c>/<c>swk</c>/<c>fido</c>, or an MFA <c>acr</c>).
    /// </summary>
    public bool MfaSatisfied { get; init; }

    /// <summary>
    /// Flow purpose recorded in the server-side state ticket: <see cref="ExternalAuthPurposes.Login"/> or
    /// <see cref="ExternalAuthPurposes.Link"/>.
    /// </summary>
    public string Purpose { get; init; } = ExternalAuthPurposes.Login;

    /// <summary>For <see cref="ExternalAuthPurposes.Link"/>: the user the ticket was issued for.</summary>
    public Guid? LinkUserId { get; init; }

    /// <summary>For <see cref="ExternalAuthPurposes.Link"/>: that user's tenant (null for platform users).</summary>
    public Guid? LinkTenantId { get; init; }

    /// <summary>Whether the IdP is configured to be trusted as an MFA source (<c>IdentityProvider.TrustIdpMfa</c>).</summary>
    public bool TrustIdpMfa { get; init; }

    /// <summary>Whether the IdP is enabled for operator authentication (<c>IdentityProvider.EnabledForOperationalUsers</c>).</summary>
    public bool EnabledForOperationalUsers { get; init; } = true;

    /// <summary>Whether the IdP is enabled for end-user authentication (<c>IdentityProvider.EnabledForCustomerAccounts</c>).</summary>
    public bool EnabledForCustomerAccounts { get; init; } = true;

    /// <summary>Validated origin to return to after central callback handoff.</summary>
    public string? ReturnOrigin { get; init; }

    /// <summary>Sanitized relative return path captured at initiation.</summary>
    public string? ReturnPath { get; init; }

    /// <summary>Optional target tenant identifier captured at initiation.</summary>
    public Guid? TargetTenantId { get; init; }

    /// <summary>Optional target tenant code captured at initiation.</summary>
    public string? TargetTenantCode { get; init; }

    /// <summary>Persistent session preference persisted in the state ticket.</summary>
    public bool StaySignedIn { get; init; }

    /// <summary>Expected principal type (<c>user</c> or <c>user</c>).</summary>
    public string? ExpectedPrincipalType { get; init; }

    /// <summary>Federation protocol resolved from ticket (<c>oidc</c> or <c>oauth2</c>).</summary>
    public string Protocol { get; init; } = "oidc";

    /// <summary>43-char base64url SHA-256 browser CSRF binding hash carried from initiation (<c>ASVS V10.2.2</c>).</summary>
    public string? BrowserBindingHash { get; init; }
}

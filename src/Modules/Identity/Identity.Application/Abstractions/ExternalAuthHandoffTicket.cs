using Identity.Application.Commands.Auth;

namespace Identity.Application.Abstractions;

/// <summary>
/// Unified server-side handoff payload bridging canonical OIDC/SAML callbacks on <c>api.scripe.org</c>
/// with <c>auth.scripe.org/sso/continue</c>, same-site <c>scripe.org</c> apps, and verified tenant
/// custom domains via single-use SHA-256-indexed tickets (<c>GAP-04</c>).
/// </summary>
public sealed class ExternalAuthHandoffTicket
{
    /// <summary>256-bit state bound to the handoff redirect for CSRF verification.</summary>
    public required string State { get; init; }

    /// <summary>Federation protocol: <c>oidc</c>, <c>oauth2</c>, or <c>saml</c>.</summary>
    public required string Protocol { get; init; }

    /// <summary>Authoritative flow purpose: <c>login</c> or <c>link</c>.</summary>
    public required string Purpose { get; init; }

    /// <summary>Validated destination origin that initiated authentication.</summary>
    public string? ReturnOrigin { get; init; }

    /// <summary>Sanitized relative return path within <see cref="ReturnOrigin"/>.</summary>
    public string ReturnPath { get; init; } = "/";

    /// <summary>Optional target tenant identifier resolved from initiation context.</summary>
    public Guid? TargetTenantId { get; init; }

    /// <summary>Optional target tenant code resolved from initiation context.</summary>
    public string? TargetTenantCode { get; init; }

    /// <summary>True when the user opted into persistent session lifetime.</summary>
    public bool StaySignedIn { get; init; }

    /// <summary>Principal type when known (<c>admin</c>, <c>user</c>, or <c>unknown</c>).</summary>
    public string? PrincipalType { get; init; }

    /// <summary>Optional authenticated principal identifier bound to this handoff ticket.</summary>
    public Guid? PrincipalId { get; init; }

    /// <summary>
    /// Administrator ID captured at link initiation; redemption MUST reject callers whose
    /// authenticated user ID does not match when <see cref="Purpose"/> is <c>link</c>.
    /// </summary>
    public Guid? ExpectedLinkAdminId { get; init; }

    /// <summary>True when external account linking succeeded (zero session tokens minted).</summary>
    public bool Linked { get; init; }

    /// <summary>
    /// Deferred <c>ExternalLogins</c> persistence payload populated by anonymous OIDC/SAML callbacks so the DB row
    /// is inserted only after authenticated handoff redemption proves caller ownership.
    /// </summary>
    public ExternalAuthPendingLinkData? PendingExternalLink { get; init; }

    /// <summary>Display/technical provider name.</summary>
    public string? ProviderName { get; init; }

    /// <summary>Verified email claim returned by the external IdP.</summary>
    public string? Email { get; init; }

    /// <summary>External subject identifier or NameID when applicable.</summary>
    public string? ProviderKey { get; init; }

    /// <summary>Encrypted identity provider identifier.</summary>
    public string? IdentityProviderId { get; init; }

    /// <summary>True when the user must choose an account/workspace before session issuance.</summary>
    public bool RequiresWorkspaceSelection { get; init; }

    /// <summary>Single-use continuation token for workspace selection.</summary>
    public string? WorkspaceSelectionToken { get; init; }

    /// <summary>Candidate workspaces when <see cref="RequiresWorkspaceSelection"/> is true.</summary>
    public IReadOnlyList<OidcWorkspaceDto>? AvailableWorkspaces { get; init; }

    /// <summary>True when MFA challenge verification is still required.</summary>
    public bool Requires2FA { get; init; }

    /// <summary>Single-use pending 2FA challenge token.</summary>
    public string? TwoFactorPendingToken { get; init; }

    /// <summary>Short-lived JWT access token issued on completed login.</summary>
    public string? AccessToken { get; init; }

    /// <summary>Single-use refresh token (handled by CookieAuthMiddleware / S2S relay).</summary>
    public string? RefreshToken { get; init; }

    /// <summary>Access token UTC expiration.</summary>
    public DateTime? ExpiresAt { get; init; }

    /// <summary>Resolved tenant subscription status.</summary>
    public string? SubscriptionStatus { get; init; }

    /// <summary>Resolved billing grace phase if any.</summary>
    public string? GracePhase { get; init; }

    /// <summary>Resolved tenant edition name.</summary>
    public string? EditionName { get; init; }

    /// <summary>True when first-login password change is required.</summary>
    public bool MustChangePassword { get; init; }

    /// <summary>True when policy requires immediate MFA enrollment.</summary>
    public bool RequireMfaEnrollment { get; init; }

    /// <summary>43-char base64url SHA-256 browser binding hash enforced at <c>/sso/handoff</c> (<c>ASVS V10.2.2</c>).</summary>
    public string? BrowserBindingHash { get; init; }

    /// <summary>UTC creation timestamp.</summary>
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
}

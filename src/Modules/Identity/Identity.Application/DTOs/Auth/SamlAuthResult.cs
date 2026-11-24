using System.Text.Json.Serialization;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Result of SAML SSO authentication containing issued tokens and tenant subscription metadata.
/// For a hybrid-MFA challenge (<see cref="Requires2FA"/>) the tokens are empty and
/// <see cref="TwoFactorPendingToken"/> must be redeemed through the 2FA verification flow; for an
/// account-link operation (<see cref="Linked"/>) no tokens are issued at all.
/// </summary>
public sealed record SamlAuthResult(
    string AccessToken,
    string RefreshToken,
    string Type,
    string? SubscriptionStatus,
    string? GracePhase,
    string? EditionName,
    bool Requires2FA = false,
    string? TwoFactorPendingToken = null,
    bool Linked = false,
    DateTime? ExpiresAt = null,
    bool MustChangePassword = false,
    bool StaySignedIn = false,
    bool RequireMfaEnrollment = false,
    bool RequiresWorkspaceSelection = false,
    string? WorkspaceSelectionToken = null,
    IReadOnlyList<OidcWorkspaceDto>? AvailableWorkspaces = null,
    string? Email = null,
    string? ProviderName = null,
    string? ProviderKey = null,
    string? IdentityProviderId = null,
    string? ReturnOrigin = null,
    string? ReturnPath = null,
    Guid? TargetTenantId = null,
    string? TargetTenantCode = null,
    Guid? ExpectedLinkAdminId = null,
    bool DeferExternalLinkCommit = false,
    Guid? RawIdentityProviderId = null,
    string? DisplayName = null,
    [property: JsonIgnore] string? BrowserBindingHash = null
);

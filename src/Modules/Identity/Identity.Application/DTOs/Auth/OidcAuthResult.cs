using System.Text.Json.Serialization;
using Core.Application.Authorization;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Authentication result returned by OIDC callback and workspace-selection handlers.
/// </summary>
public sealed record OidcAuthResult(
    bool RequiresWorkspaceSelection,
    bool NoLinkedAccount = false,
    IReadOnlyList<OidcWorkspaceDto>? AvailableWorkspaces = null,
    string? Token = null,
    string? Type = null, // user or customer_account
    string? AccessToken = null,
    string? RefreshToken = null,
    DateTime? ExpiresAt = null,
    string? ProviderName = null,
    string? Email = null,
    string? Name = null,
    string? ProviderKey = null,
    string? IdentityProviderId = null,
    string? SubscriptionStatus = null,
    string? GracePhase = null,
    string? EditionName = null,
    bool Requires2FA = false,
    string? TwoFactorPendingToken = null,
    bool StaySignedIn = false,
    bool MustChangePassword = false,
    bool Linked = false,
    bool RequireMfaEnrollment = false,
    string? ReturnOrigin = null,
    string? ReturnPath = null,
    Guid? TargetTenantId = null,
    string? TargetTenantCode = null,
    Guid? ExpectedLinkAdminId = null,
    string? HandoffCode = null,
    string? HandoffState = null,
    bool DeferExternalLinkCommit = false,
    Guid? RawIdentityProviderId = null,
    [property: JsonIgnore] string? BrowserBindingHash = null
)
{
    /// <summary>
    /// Maps the shared external-admin login outcome (full session or pending second factor) onto an OIDC result.
    /// </summary>
    public static OidcAuthResult FromExternalLogin(
        Identity.Application.Abstractions.ExternalAdminLoginOutcome session,
        string? providerName,
        string? email
    ) =>
        session.Requires2FA
            ? new OidcAuthResult(
                RequiresWorkspaceSelection: false,
                Type: AccountPrincipalTypes.User,
                ProviderName: providerName,
                Email: email,
                Requires2FA: true,
                TwoFactorPendingToken: session.TwoFactorPendingToken,
                StaySignedIn: session.StaySignedIn
            )
            : new OidcAuthResult(
                RequiresWorkspaceSelection: false,
                Type: AccountPrincipalTypes.User,
                AccessToken: session.AccessToken,
                RefreshToken: session.RefreshToken,
                ExpiresAt: session.ExpiresAt,
                ProviderName: providerName,
                Email: email,
                SubscriptionStatus: session.SubscriptionStatus,
                GracePhase: session.GracePhase,
                EditionName: session.EditionName,
                StaySignedIn: session.StaySignedIn,
                MustChangePassword: session.MustChangePassword,
                RequireMfaEnrollment: session.RequireMfaEnrollment
            );
}

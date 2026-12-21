using System.Text.Json.Serialization;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Response DTO for authentication tokens
/// </summary>
/// <param name="AccessToken">Issued JWT access token, or null in checkout mode.</param>
/// <param name="RefreshToken">Issued refresh token, or null in checkout mode.</param>
/// <param name="ExpiresAt">UTC expiration timestamp.</param>
/// <param name="Requires2FA">True if multi-factor authentication completion is required.</param>
/// <param name="StaySignedIn">True if extended refresh token persistence was requested.</param>
/// <param name="MustChangePassword">When true, the admin must change their password before accessing the system.</param>
/// <param name="SubscriptionStatus">Current subscription status (Active, PendingPayment, PastDue, etc.).</param>
/// <param name="GracePhase">Grace period phase when PastDue (Warning, Reduced, Fallback, Expired). Null otherwise.</param>
/// <param name="EditionName">Edition name the tenant is subscribed to.</param>
/// <param name="UserProfile">The user profile of the logged-in admin. Avoids an extra getCurrentPrincipal() round-trip.</param>
/// <param name="RequiresWorkspaceSelection">When true, the email matches multiple tenant admins. No tokens are issued — the frontend should show a workspace picker. After the user selects a workspace, re-call login with the chosen tenantId.</param>
/// <param name="AvailableWorkspaces">When RequiresWorkspaceSelection is true, contains the list of available workspaces for the authenticated email. Used to populate the workspace picker UI.</param>
/// <param name="DefaultRedirectPath">Frontend redirect path after successful login. "/" for super admins and tenant admins with admin workspace access. "/hub" for platform admins without admin workspace, and tenant admins without admin workspace.</param>
/// <param name="LastWorkspaceKey">The workspace key the admin last used — used by the Hub to auto-highlight or auto-redirect to the last active workspace for a seamless re-entry experience. Null for first-time logins.</param>
/// <param name="TwoFactorPendingToken">Passwordless second-factor ticket (5-minute, single-use, account-bound). Set together with <c>Requires2FA = true</c> by SSO, SAML, magic-link, phone-OTP, and user logins; redeem via <c>Verify2FACommand</c> / <c>VerifyCustomerAccount2FACommand</c> without a password.</param>
/// <param name="RequireMfaEnrollment">When true, tenant/edition policy requires 2FA enrollment before full API access is granted (enforced after <c>MustChangePassword</c>).</param>
/// <param name="HandoffCode">Single-use handoff code when completing hybrid-2FA SSO for a verified cross-origin custom domain.</param>
/// <param name="HandoffState">CSRF-bound state paired with <paramref name="HandoffCode"/>.</param>
/// <param name="ReturnOrigin">Verified target origin for post-MFA handoff redemption.</param>
/// <param name="ReturnPath">Sanitized relative destination path on <paramref name="ReturnOrigin"/>.</param>
/// <param name="IsExternalSsoFlow">Server-internal flag indicating completion of a federated SSO (<c>oidc</c>/<c>oauth2</c>/<c>saml</c>) pending-ticket 2FA challenge so <c>scr.oidc.session</c> is preserved.</param>
public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    bool Requires2FA = false,
    bool StaySignedIn = false,
    bool MustChangePassword = false,
    string? SubscriptionStatus = null,
    string? GracePhase = null,
    string? EditionName = null,
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile = null,
    bool RequiresWorkspaceSelection = false,
    IReadOnlyList<WorkspaceChoiceDto>? AvailableWorkspaces = null,
    string DefaultRedirectPath = "/",
    string? LastWorkspaceKey = null,
    string? TwoFactorPendingToken = null,
    bool RequireMfaEnrollment = false,
    string? HandoffCode = null,
    string? HandoffState = null,
    string? ReturnOrigin = null,
    string? ReturnPath = null,
    [property: JsonIgnore] bool IsExternalSsoFlow = false
)
{
    /// <summary>
    /// Builds the "second factor still required" response for passwordless primary factors
    /// (SSO, SAML, magic link, phone OTP): no access/refresh tokens, only the pending ticket.
    /// </summary>
    /// <param name="twoFactorPendingToken">Token issued by <c>ITwoFactorPendingTicketService.IssueAsync</c>.</param>
    /// <param name="staySignedIn">Echoed so the client can resubmit it with the second factor.</param>
    public static TokenResponse TwoFactorChallenge(
        string twoFactorPendingToken,
        bool staySignedIn = false
    ) =>
        new(
            AccessToken: string.Empty,
            RefreshToken: string.Empty,
            ExpiresAt: DateTime.MinValue,
            Requires2FA: true,
            StaySignedIn: staySignedIn,
            TwoFactorPendingToken: twoFactorPendingToken
        );
}

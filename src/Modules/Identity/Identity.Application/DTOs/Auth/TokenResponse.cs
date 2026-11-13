namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Response DTO for authentication tokens
/// </summary>
public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    bool Requires2FA = false,
    bool StaySignedIn = false,
    /// <summary>When true, the admin must change their password before accessing the system.</summary>
    bool MustChangePassword = false,
    /// <summary>Current subscription status (Active, PendingPayment, PastDue, etc.).</summary>
    string? SubscriptionStatus = null,
    /// <summary>Grace period phase when PastDue (Warning, Reduced, Fallback, Expired). Null otherwise.</summary>
    string? GracePhase = null,
    /// <summary>Edition name the tenant is subscribed to.</summary>
    string? EditionName = null,
    /// <summary>The user profile of the logged-in admin. Avoids an extra getCurrentPrincipal() round-trip.</summary>
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile = null,
    /// <summary>
    /// When true, the email matches multiple tenant admins.
    /// No tokens are issued — the frontend should show a workspace picker.
    /// After the user selects a workspace, re-call login with the chosen tenantId.
    /// </summary>
    bool RequiresWorkspaceSelection = false,
    /// <summary>
    /// When RequiresWorkspaceSelection is true, contains the list of available workspaces
    /// for the authenticated email. Used to populate the workspace picker UI.
    /// </summary>
    IReadOnlyList<WorkspaceChoiceDto>? AvailableWorkspaces = null,
    /// <summary>
    /// Frontend redirect path after successful login.
    /// "/" for super admins and tenant admins with admin workspace access.
    /// "/hub" for platform admins without admin workspace, and tenant admins without admin workspace.
    /// </summary>
    string DefaultRedirectPath = "/",
    /// <summary>
    /// The workspace key the admin last used — used by the Hub to auto-highlight
    /// or auto-redirect to the last active workspace for a seamless re-entry experience.
    /// Null for first-time logins.
    /// </summary>
    string? LastWorkspaceKey = null
);

/// <summary>
/// A single workspace option returned during multi-tenant login discovery.
/// Contains only display-safe information — no tokens or sensitive data.
/// </summary>
public sealed record WorkspaceChoiceDto(
    /// <summary>Encrypted tenant ID — used as the tenantId parameter for the second login call.</summary>
    string TenantId,
    /// <summary>Tenant code — used to build /login?_tenant={code} URL.</summary>
    string TenantCode,
    /// <summary>Display name of the workspace.</summary>
    string TenantName,
    /// <summary>Logo URL for branding in the workspace picker card.</summary>
    string? LogoUrl,
    /// <summary>True if this is the platform super admin workspace (no tenant).</summary>
    bool IsPlatformAdmin,
    /// <summary>False if account setup is still pending — card shown as disabled with "Setup pending" label.</summary>
    bool IsActivated,
    /// <summary>
    /// True when the workspace cannot be entered: tenant suspended, tenant cancelled, or admin deactivated.
    /// Distinct from IsActivated (which is specifically for pending first-time setup).
    /// Card is shown but non-clickable, with DisabledReason as a tooltip/label.
    /// </summary>
    bool IsDisabled = false,
    /// <summary>
    /// Human-readable reason the workspace is disabled (e.g. "Suspended", "Cancelled", "Account deactivated").
    /// Null when IsDisabled is false.
    /// </summary>
    string? DisabledReason = null,
    /// <summary>
    /// True when the password entered matched this specific workspace's credentials.
    /// False = wrong password for this workspace — card shows a lock icon +
    /// inline password form so user can unlock without going back.
    /// </summary>
    bool IsPasswordVerified = false,
    /// <summary>
    /// True when the account for this workspace is currently locked out (too many failed attempts).
    /// Card is fully disabled — user must wait until LockedUntil expires.
    /// </summary>
    bool IsLocked = false,
    /// <summary>
    /// UTC timestamp when the lockout expires (only set when IsLocked = true).
    /// Frontend uses this to show a countdown timer.
    /// </summary>
    DateTime? LockedUntil = null
);

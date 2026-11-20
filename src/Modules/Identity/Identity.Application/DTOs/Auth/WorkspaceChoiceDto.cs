namespace Identity.Application.DTOs.Auth;

/// <summary>
/// A single workspace option returned during multi-tenant login discovery.
/// Contains only display-safe information — no tokens or sensitive data.
/// </summary>
/// <param name="TenantId">Encrypted tenant ID — used as the tenantId parameter for the second login call.</param>
/// <param name="TenantCode">Tenant code — used to build /login?_tenant={code} URL.</param>
/// <param name="TenantName">Display name of the workspace.</param>
/// <param name="LogoUrl">Logo URL for branding in the workspace picker card.</param>
/// <param name="IsPlatformAdmin">True if this is the platform super admin workspace (no tenant).</param>
/// <param name="IsActivated">False if account setup is still pending — card shown as disabled with "Setup pending" label.</param>
/// <param name="IsDisabled">True when the workspace cannot be entered: tenant suspended, tenant cancelled, or admin deactivated. Distinct from IsActivated (which is specifically for pending first-time setup). Card is shown but non-clickable, with DisabledReason as a tooltip/label.</param>
/// <param name="DisabledReason">Human-readable reason the workspace is disabled (e.g. "Suspended", "Cancelled", "Account deactivated"). Null when IsDisabled is false.</param>
/// <param name="IsPasswordVerified">True when the password entered matched this specific workspace's credentials. False = wrong password for this workspace — card shows a lock icon + inline password form so user can unlock without going back.</param>
/// <param name="IsLocked">True when the account for this workspace is currently locked out (too many failed attempts). Card is fully disabled — user must wait until LockedUntil expires.</param>
/// <param name="LockedUntil">UTC timestamp when the lockout expires (only set when IsLocked = true). Frontend uses this to show a countdown timer.</param>
public sealed record WorkspaceChoiceDto(
    string TenantId,
    string TenantCode,
    string TenantName,
    string? LogoUrl,
    bool IsPlatformAdmin,
    bool IsActivated,
    bool IsDisabled = false,
    string? DisabledReason = null,
    bool IsPasswordVerified = false,
    bool IsLocked = false,
    DateTime? LockedUntil = null
);

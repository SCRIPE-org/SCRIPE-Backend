using System.Security.Claims;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;

namespace Core.Application.Authorization;

/// <summary>
/// Handler for permission-based authorization.
/// Resolves permissions from server-side cache instead of JWT claims.
/// </summary>
public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequiredAttribute>
{
    private readonly IAdminPermissionCache _permissionCache;

    public PermissionAuthorizationHandler(IAdminPermissionCache permissionCache)
    {
        _permissionCache = permissionCache;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequiredAttribute requirement
    )
    {
        if (!context.User.Identity?.IsAuthenticated ?? true)
        {
            return;
        }

        var isAdmin = context.User.FindFirst("admin")?.Value == "true";
        if (!isAdmin)
        {
            return;
        }

        // A prior "PendingPayment" bypass used to grant billing.manage/subscriptions.assign
        // unconditionally to any admin whose OWN tenant was in that (routine, trivially-
        // reachable — every new signup starts there) status, regardless of their actual role
        // permissions. Neither permission is wired to any default role's seed data, so this
        // bypass was the sole path granting them at all — and it granted them for every
        // {tenantId} an endpoint accepted, not just the caller's own: full cross-tenant
        // subscription mutation plus the platform-wide billing dashboard. Removed outright
        // rather than scoped in place — this authorization handler only sees the requirement
        // and the caller's claims, not the target resource, so any in-place scoping here would
        // still trust route data. Self-service "pay an overdue tenant's own bill" needs an
        // explicit, resource-scoped mechanism, not a blanket permission grant.
        // See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-1.

        var adminIdClaim = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(adminIdClaim, out var adminId))
        {
            return;
        }

        // Personal Access Tokens (scr_pat_...) NEVER inherit the SystemProtected god-mode bypass
        // and must hold the specific permission in their intersected `pat_scope` claims.
        var isPat = string.Equals(
            context.User.FindFirst("auth_method")?.Value,
            "pat",
            StringComparison.Ordinal
        );
        if (isPat)
        {
            var hasPatScope = context.User.Claims.Any(c =>
                c.Type == "pat_scope"
                && string.Equals(
                    c.Value,
                    requirement.Permission,
                    StringComparison.OrdinalIgnoreCase
                )
            );
            if (!hasPatScope)
            {
                return;
            }
        }

        var isProtected = await _permissionCache.GetIsSystemProtectedAdminAsync(adminId);

        if (!isPat && isProtected)
        {
            context.Succeed(requirement);
            return;
        }

        var permissions = await _permissionCache.GetPermissionsAsync(adminId);

        if (!permissions.Contains(requirement.Permission) && !(isPat && isProtected))
        {
            return;
        }

        // Defense-in-depth: TenantPermissionManager already refuses to GRANT a PlatformOnly
        // permission to a tenant-scoped role, but that is a grant-time filter only — it does
        // nothing for a role that already carries a stale grant from before that filter existed
        // (the exact scenario this codebase's own Master Ledger records as needing a manual
        // per-tenant ResyncTenantPermissionsCommand run, not something enforced automatically).
        // Re-checking here closes that gap categorically instead of depending on every tenant
        // having already been resynced.
        var platformOnlyCodes = await _permissionCache.GetPlatformOnlyPermissionCodesAsync();
        if (platformOnlyCodes.Contains(requirement.Permission))
        {
            var tenantIdClaim = context.User.FindFirst("tenantId")?.Value;
            if (!string.IsNullOrEmpty(tenantIdClaim))
            {
                return;
            }
        }

        context.Succeed(requirement);
    }
}

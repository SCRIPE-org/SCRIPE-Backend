using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.SignalR;

namespace Core.Application.Authorization;

/// <summary>
/// Handler for permission-based authorization.
/// Resolves permissions from server-side cache (or standing membership context) instead of JWT claims,
/// and enforces live tenant edition/override feature gates via <see cref="IFeatureChecker"/> and
/// <see cref="IPermissionCatalogCache"/>.
/// </summary>
public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequiredAttribute>
{
    private readonly IUserPermissionCache _permissionCache;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;
    private readonly ICurrentUser? _currentUser;
    private readonly IHttpContextAccessor? _httpContextAccessor;

    public PermissionAuthorizationHandler(
        IUserPermissionCache permissionCache,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null,
        ICurrentUser? currentUser = null,
        IHttpContextAccessor? httpContextAccessor = null
    )
    {
        _permissionCache = permissionCache;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
        _currentUser = currentUser;
        _httpContextAccessor = httpContextAccessor;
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

        if (!AccountPrincipalTypes.HasOperationalUserOrApiKeyClaim(context.User))
        {
            return;
        }

        // A prior "PendingPayment" bypass used to grant billing.manage/subscriptions.assign
        // unconditionally to any user whose OWN tenant was in that (routine, trivially-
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

        var userIdClaim = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            return;
        }

        // Personal Access Tokens (scr_pat_...) NEVER inherit the SystemProtected god-mode bypass
        // and must hold the specific permission in their intersected `pat_scope` claims.
        var authMethod = context.User.FindFirst("auth_method")?.Value;
        var isPat = string.Equals(authMethod, "pat", StringComparison.Ordinal);
        var isApiKey = string.Equals(authMethod, "api_key", StringComparison.OrdinalIgnoreCase);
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

        var httpContext = ResolveHttpContext(context.Resource);
        var claimTenantId = ResolveClaimTenantId(context.User);

        // API keys authenticate strictly against the request-scoped effective security context
        // populated by ApiKeyUsageMiddleware — never query IUserPermissionCache by apiKey.Id.
        if (isApiKey)
        {
            if (
                httpContext?.Items.TryGetValue(
                    ApiKeyRequestItemKeys.EffectiveSecurityContext,
                    out var apiKeyCtxObj
                ) != true
                || apiKeyCtxObj is not ApiKeyEffectiveSecurityContext apiKeyCtx
                || apiKeyCtx.ApiKeyId != userId
                || !claimTenantId.HasValue
                || apiKeyCtx.TenantId == Guid.Empty
                || apiKeyCtx.TenantId != claimTenantId.Value
                || !apiKeyCtx.Permissions.Contains(requirement.Permission)
                || _permissionCatalog?.IsPlatformOnly(requirement.Permission) == true
            )
            {
                return;
            }

            if (
                apiKeyCtx.TenantId != Guid.Empty
                && _featureChecker is not null
                && _permissionCatalog is not null
                && !await _permissionCatalog.IsPermissionFeatureEnabledAsync(
                    requirement.Permission,
                    _featureChecker,
                    apiKeyCtx.TenantId
                )
            )
            {
                return;
            }

            context.Succeed(requirement);
            return;
        }

        var isMembershipContext =
            _currentUser?.IsMembershipContext == true
            || (
                httpContext?.Items.TryGetValue(
                    TenantContextRequestItemKeys.ValidatedContextMode,
                    out var modeObj
                ) == true
                && string.Equals(
                    modeObj as string,
                    TenantContextRequestItemKeys.MembershipMode,
                    StringComparison.Ordinal
                )
            );

        var isProtected =
            !isPat
            && !isMembershipContext
            && await _permissionCache.GetIsSystemProtectedUserAsync(userId);

        if (!isProtected)
        {
            if (isMembershipContext)
            {
                if (
                    !HasMembershipPermission(
                        context.User,
                        httpContext,
                        requirement.Permission,
                        isPat
                    )
                )
                {
                    return;
                }
            }
            else
            {
                var permissions = await _permissionCache.GetPermissionsAsync(userId);
                if (permissions is null || !permissions.Contains(requirement.Permission))
                {
                    return;
                }
            }
        }

        // Defense-in-depth: TenantPermissionManager already refuses to GRANT a PlatformOnly
        // permission to a tenant-scoped role, but that is a grant-time filter only — it does
        // nothing for a role that already carries a stale grant from before that filter existed
        // (the exact scenario this codebase's own Master Ledger records as needing a manual
        // per-tenant ResyncTenantPermissionsCommand run, not something enforced automatically).
        // Re-checking here closes that gap categorically instead of depending on every tenant
        // having already been resynced — and blocks standing TenantMembership callers as well.
        var isPlatformOnly =
            _permissionCatalog?.IsPlatformOnly(requirement.Permission)
            ?? (await _permissionCache.GetPlatformOnlyPermissionCodesAsync())?.Contains(
                requirement.Permission
            ) == true;

        if (isPlatformOnly && (claimTenantId.HasValue || isMembershipContext))
        {
            return;
        }

        var effectiveTenantId = ResolveEffectiveTenantId(claimTenantId, httpContext);
        if (
            effectiveTenantId.HasValue
            && effectiveTenantId.Value != Guid.Empty
            && !isPlatformOnly
            && _featureChecker is not null
            && _permissionCatalog is not null
        )
        {
            var isPlatformUserEndpoint =
                httpContext?.GetEndpoint()?.Metadata.GetMetadata<PlatformUserOnlyAttribute>()
                is not null;
            var requiredFeatures = _permissionCatalog.GetRequiredFeatures(requirement.Permission);
            var isPlatformIdentityProviderForHost =
                !claimTenantId.HasValue
                && !isMembershipContext
                && !isPat
                && requiredFeatures.Count > 0
                && requiredFeatures.All(f =>
                    f.StartsWith("Identity.IdentityProviders", StringComparison.OrdinalIgnoreCase)
                );

            if (
                !isPlatformUserEndpoint
                && !isPlatformIdentityProviderForHost
                && !await _permissionCatalog.IsPermissionFeatureEnabledAsync(
                    requirement.Permission,
                    _featureChecker,
                    effectiveTenantId.Value
                )
            )
            {
                return;
            }
        }

        context.Succeed(requirement);
    }

    private bool HasMembershipPermission(
        ClaimsPrincipal user,
        HttpContext? httpContext,
        string permission,
        bool isPat
    )
    {
        if (isPat)
        {
            var hasPatScope = user.Claims.Any(c =>
                c.Type == "pat_scope"
                && string.Equals(c.Value, permission, StringComparison.OrdinalIgnoreCase)
            );
            if (!hasPatScope)
            {
                return false;
            }
        }

        if (_currentUser is not null)
        {
            return _currentUser.Permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);
        }

        if (
            httpContext?.Items.TryGetValue(
                TenantContextRequestItemKeys.EffectivePermissions,
                out var effectivePermsObj
            ) == true
            && effectivePermsObj is HashSet<string> effectivePermissions
        )
        {
            return effectivePermissions.Contains(permission);
        }

        return false;
    }

    private Guid? ResolveClaimTenantId(ClaimsPrincipal user)
    {
        if (_currentUser?.ClaimTenantId is { } claimTenantId && claimTenantId != Guid.Empty)
        {
            return claimTenantId;
        }

        var tenantIdClaim = user.FindFirst("tenantId")?.Value ?? user.FindFirst("tenant_id")?.Value;
        return Guid.TryParse(tenantIdClaim, out var parsed) && parsed != Guid.Empty ? parsed : null;
    }

    private Guid? ResolveEffectiveTenantId(Guid? claimTenantId, HttpContext? httpContext)
    {
        if (_currentUser?.TenantId is { } currentTenantId && currentTenantId != Guid.Empty)
        {
            return currentTenantId;
        }

        if (
            httpContext?.Items.TryGetValue(
                TenantContextRequestItemKeys.ValidatedTenantId,
                out var validatedObj
            ) == true
            && validatedObj is Guid validatedTenantId
            && validatedTenantId != Guid.Empty
        )
        {
            return validatedTenantId;
        }

        return claimTenantId;
    }

    private HttpContext? ResolveHttpContext(object? resource) =>
        resource switch
        {
            HttpContext httpContext => httpContext,
            AuthorizationFilterContext filterContext => filterContext.HttpContext,
            HubInvocationContext hubContext => hubContext.Context.GetHttpContext(),
            _ => _httpContextAccessor?.HttpContext,
        };
}

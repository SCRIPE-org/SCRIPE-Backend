using System.Net;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Constants;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace API.Middleware;

/// <summary>
/// Validates tenant-context switching before the selected tenant becomes ambient scope.
/// </summary>
/// <remarks>
/// Supports hierarchy/grant-backed <c>tenants.drill_down</c> AND standing membership
/// <c>identity_context.switch</c> without cross-escalating permissions or allowing inactive/suspended targets.
/// </remarks>
public class TenantContextMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantContextMiddleware> _logger;

    private const string TenantContextHeader = "X-Tenant-Context";
    private const string DrillDownPermission = "tenants.drill_down";
    private const string SwitchPermission = "identity_context.switch";

    public TenantContextMiddleware(RequestDelegate next, ILogger<TenantContextMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ITenantHierarchyService tenantHierarchy,
        ITenantContextGrantVerifier tenantContextGrantVerifier
    )
    {
        ClearRequestContextItems(context);

        if (context.User.Identity?.IsAuthenticated != true && !currentUser.Id.HasValue)
        {
            await _next(context);
            return;
        }

        // Cold-cache warm BEFORE early return or synchronous currentUser.HasPermission checks
        // (#72 #3, #78 #1, #208): [Authorize]-only endpoints without [PermissionRequired] rely
        // synchronously on CurrentUserService.HasPermission after restarts or InvalidateAll(), even
        // when X-Tenant-Context is absent. Skip machine X-API-Key callers (primed inline) and
        // explicit end-user tokens (user == "false").
        var isApiKeyCaller = string.Equals(
            context.User.FindFirst("auth_method")?.Value,
            "api_key",
            StringComparison.Ordinal
        );
        var isExplicitNonOperationalUser = string.Equals(
            context.User.FindFirst("operational_user")?.Value,
            "false",
            StringComparison.OrdinalIgnoreCase
        );
        if (
            !isApiKeyCaller
            && !isExplicitNonOperationalUser
            && currentUser.Id is { } callerUserId
            && callerUserId != Guid.Empty
        )
        {
            var permissionCache = context.RequestServices?.GetService<IUserPermissionCache>();
            if (permissionCache is not null)
            {
                await permissionCache.GetPermissionsAsync(callerUserId, context.RequestAborted);
                await permissionCache.GetIsSystemProtectedUserAsync(
                    callerUserId,
                    context.RequestAborted
                );
            }
        }

        var tenantContextHeader = context.Request.Headers[TenantContextHeader].FirstOrDefault();
        if (string.IsNullOrEmpty(tenantContextHeader))
        {
            await _next(context);
            return;
        }

        if (isApiKeyCaller)
        {
            await WriteForbiddenAsync(
                context,
                "TENANT_CONTEXT_FORBIDDEN",
                "API keys cannot switch tenant context."
            );
            return;
        }

        var hasDrillDown = currentUser.HasPermission(DrillDownPermission);
        var hasSwitch = currentUser.HasPermission(SwitchPermission);
        if (!hasDrillDown && !hasSwitch)
        {
            _logger.LogWarning(
                "User {UserId} attempted tenant context switch to '{TenantContext}' without {Permission} or {SwitchPermission} permission",
                currentUser.Id,
                tenantContextHeader,
                DrillDownPermission,
                SwitchPermission
            );

            await WriteForbiddenAsync(
                context,
                "TENANT_CONTEXT_FORBIDDEN",
                $"You do not have permission to switch tenant context. Missing permission: {DrillDownPermission}"
            );
            return;
        }

        var targetTenantId = idEncryption.TryDecrypt(tenantContextHeader);
        if (targetTenantId is null || targetTenantId == Guid.Empty)
        {
            _logger.LogWarning(
                "User {UserId} sent an undecryptable {Header} value",
                currentUser.Id,
                TenantContextHeader
            );

            await WriteForbiddenAsync(
                context,
                "TENANT_CONTEXT_INVALID",
                "The tenant context supplied is not valid."
            );
            return;
        }

        var services = context.RequestServices;
        var tenantRepo = services?.GetService<ITenantRepository>();
        if (tenantRepo is not null)
        {
            var isActive = await tenantRepo.IsActiveTenantAsync(
                targetTenantId.Value,
                context.RequestAborted
            );
            if (!isActive)
            {
                await WriteForbiddenAsync(
                    context,
                    "TENANT_CONTEXT_OUT_OF_SCOPE",
                    "You may only switch context to an active tenant."
                );
                return;
            }
        }

        if (
            hasDrillDown
            && await IsDrillDownPermittedAsync(
                context,
                currentUser,
                targetTenantId.Value,
                tenantHierarchy,
                tenantContextGrantVerifier,
                services
            )
        )
        {
            context.Items[TenantContextRequestItemKeys.ValidatedTenantId] = targetTenantId.Value;
            context.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
                TenantContextRequestItemKeys.DrillDownMode;
            await _next(context);
            return;
        }

        if (hasSwitch && currentUser.Id.HasValue)
        {
            var membershipResolver = services?.GetService<ITenantMembershipContextResolver>();
            if (membershipResolver is not null)
            {
                var membershipSecurity = await membershipResolver.ResolveAsync(
                    currentUser.Id.Value,
                    targetTenantId.Value,
                    context.RequestAborted
                );
                if (membershipSecurity is not null)
                {
                    context.Items[TenantContextRequestItemKeys.ValidatedTenantId] =
                        targetTenantId.Value;
                    context.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
                        TenantContextRequestItemKeys.MembershipMode;
                    context.Items[TenantContextRequestItemKeys.EffectiveRoles] =
                        membershipSecurity.Roles;
                    context.Items[TenantContextRequestItemKeys.EffectivePermissions] =
                        membershipSecurity.Permissions;
                    context.Items[TenantContextRequestItemKeys.EffectivePermissionScopes] =
                        membershipSecurity.PermissionScopes;
                    context.Items[TenantContextRequestItemKeys.EffectiveRestrictedFields] =
                        membershipSecurity.RestrictedFields
                        ?? new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                    context.Items[TenantContextRequestItemKeys.EffectivePermissionRecordScopes] =
                        membershipSecurity.PermissionRecordScopes
                        ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    context.Items[TenantContextRequestItemKeys.EffectiveBoundGrants] =
                        membershipSecurity.BoundGrants
                        ?? Array.Empty<Core.Application.Authorization.BoundGrant>();
                    await _next(context);
                    return;
                }
            }
        }

        _logger.LogWarning(
            "SECURITY: User {UserId} with tenant {CallerTenantId} attempted unauthorized switch into tenant {TargetTenantId}",
            currentUser.Id,
            currentUser.ClaimTenantId,
            targetTenantId
        );

        await WriteForbiddenAsync(
            context,
            "TENANT_CONTEXT_OUT_OF_SCOPE",
            "You may only switch context to an authorized tenant."
        );
    }

    private static void ClearRequestContextItems(HttpContext context)
    {
        context.Items.Remove(TenantContextRequestItemKeys.ValidatedTenantId);
        context.Items.Remove(TenantContextRequestItemKeys.ValidatedContextMode);
        context.Items.Remove(TenantContextRequestItemKeys.EffectiveRoles);
        context.Items.Remove(TenantContextRequestItemKeys.EffectivePermissions);
        context.Items.Remove(TenantContextRequestItemKeys.EffectivePermissionScopes);
        context.Items.Remove(TenantContextRequestItemKeys.EffectiveRestrictedFields);
        context.Items.Remove(TenantContextRequestItemKeys.EffectivePermissionRecordScopes);
        context.Items.Remove(TenantContextRequestItemKeys.EffectiveBoundGrants);
    }

    private static async Task<bool> IsDrillDownPermittedAsync(
        HttpContext context,
        ICurrentUser currentUser,
        Guid targetTenantId,
        ITenantHierarchyService tenantHierarchy,
        ITenantContextGrantVerifier tenantContextGrantVerifier,
        IServiceProvider? services
    )
    {
        var callerTenantId = currentUser.ClaimTenantId;
        if (callerTenantId.HasValue)
        {
            return await tenantHierarchy.IsDescendantOrSameAsync(
                callerTenantId.Value,
                targetTenantId,
                context.RequestAborted
            );
        }

        if (!currentUser.Id.HasValue)
        {
            return false;
        }

        if (currentUser.IsSystemProtectedUser)
        {
            return await tenantContextGrantVerifier.HasActiveGrantAsync(
                currentUser.Id.Value,
                targetTenantId,
                context.RequestAborted
            );
        }

        // Tenantless non-protected user: requires an explicit per-target OperationalScopeGrant(TenantContext).
        // Wildcard ScopeGrant("tenants.drill_down", all_tenants) must never authorize arbitrary tenant drill-down.
        var grantRepo = services?.GetService<IOperationalScopeGrantRepository>();
        return grantRepo is not null
            && await grantRepo.HasActiveTenantContextGrantAsync(
                currentUser.Id.Value,
                targetTenantId,
                context.RequestAborted
            );
    }

    private static async Task WriteForbiddenAsync(HttpContext context, string error, string message)
    {
        context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(
            new
            {
                error,
                message,
                code = 403,
            }
        );
    }
}

/// <summary>
/// Extension method for registering TenantContextMiddleware.
/// </summary>
public static class TenantContextMiddlewareExtensions
{
    public static IApplicationBuilder UseTenantContextValidation(this IApplicationBuilder app)
    {
        return app.UseMiddleware<TenantContextMiddleware>();
    }
}

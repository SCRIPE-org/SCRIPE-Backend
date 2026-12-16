using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Services;

/// <summary>
/// Shared context resolution, Super Admin immunity, role enforcement checks, and cache invalidation helpers
/// for personal per-workspace start-page entry commands.
/// </summary>
internal static class WorkspaceEntryPolicySecurityHelper
{
    internal static Guid? ResolveEffectiveTenantId(ICurrentUser currentUser) =>
        currentUser.ContextTenantId ?? currentUser.ClaimTenantId ?? currentUser.TenantId;

    internal static string ResolveContextKey(ICurrentUser currentUser) =>
        AdminWorkspaceEntryPreference.NormalizeContextKey(ResolveEffectiveTenantId(currentUser));

    internal static bool IsSuperAdminImmuneInContext(
        bool isSystemProtectedAdmin,
        bool isSuperAdmin,
        Guid? claimTenantId,
        bool isMembershipContext,
        Guid? effectiveTenantId,
        IReadOnlyList<Role>? scopedRoles
    )
    {
        var isPlatformSuperAdmin =
            !isMembershipContext
            && (isSystemProtectedAdmin || (isSuperAdmin && !claimTenantId.HasValue));

        if (isPlatformSuperAdmin)
            return true;

        return !isMembershipContext
            && effectiveTenantId.HasValue
            && (
                (claimTenantId.HasValue && isSuperAdmin)
                || (scopedRoles is not null && scopedRoles.Any(r => r.IsTenantSuperAdmin))
            );
    }

    internal static async Task<bool> IsWorkspaceEntryEnforcedForAdminAsync(
        Guid workspaceId,
        MenuAccessEvaluationResult evaluation,
        bool isSuperAdminImmune,
        IRoleWorkspaceEntryPolicyRepository? rolePolicyRepository,
        CancellationToken ct
    )
    {
        if (
            isSuperAdminImmune
            || rolePolicyRepository is null
            || evaluation.ScopedRoles is not { Count: > 0 }
        )
        {
            return false;
        }

        var authorizedLeafIds = evaluation
            .AllEvaluatedItems.Where(item =>
                item.Item.WorkspaceId == workspaceId
                && item.AccessState == MenuAccessState.Authorized
                && !item.IsHiddenInSidebar
                && LandingTargetValidator.IsValidStaticLeafHref(item.Item.Href)
            )
            .Select(item => item.Item.Id)
            .ToHashSet();

        if (authorizedLeafIds.Count == 0)
            return false;

        var roleIds = evaluation.ScopedRoles.Select(r => r.Id).Distinct().ToList();
        var policies = await rolePolicyRepository.GetByRoleIdsAsync(roleIds, ct);

        return policies.Any(p =>
            !p.IsDeleted
            && p.WorkspaceId == workspaceId
            && p.IsEnforced
            && authorizedLeafIds.Contains(p.MenuItemId)
        );
    }

    internal static async Task BumpPersonalNavigationCacheAsync(
        INavigationCacheStampService? navCacheStampService,
        Guid adminId,
        CancellationToken ct
    )
    {
        if (navCacheStampService is not null)
            await navCacheStampService.BumpUserAsync(adminId, ct);
    }

    internal static async Task TryBumpPersonalNavigationCacheAsync(
        INavigationCacheStampService? navCacheStampService,
        Guid adminId,
        ILogger? logger = null
    )
    {
        if (navCacheStampService is null || adminId == Guid.Empty)
            return;

        try
        {
            await navCacheStampService.BumpUserAsync(adminId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(
                ex,
                "Transient navigation cache stamp bump failure for Admin {AdminId} after committed role update.",
                adminId
            );
        }
    }

    internal static async Task BumpRoleNavigationCacheAsync(
        INavigationCacheStampService? navCacheStampService,
        Guid? roleTenantId,
        CancellationToken ct
    )
    {
        if (navCacheStampService is null)
            return;

        if (roleTenantId.HasValue)
            await navCacheStampService.BumpTenantAsync(roleTenantId.Value, ct);
        else
            await navCacheStampService.BumpGlobalAsync(ct);
    }

    internal static string ResolveText(ILocalizer l, string key, string fallback)
    {
        var resolved = l[key];
        return string.IsNullOrWhiteSpace(resolved) || resolved == key ? fallback : resolved;
    }
}

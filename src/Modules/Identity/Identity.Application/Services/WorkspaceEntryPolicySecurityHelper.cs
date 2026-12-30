using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Services;

/// <summary>
/// Shared context resolution, Super User immunity, role enforcement checks, and cache invalidation helpers
/// for personal per-workspace start-page entry commands.
/// </summary>
internal static class WorkspaceEntryPolicySecurityHelper
{
    internal static Guid? ResolveEffectiveTenantId(ICurrentUser currentUser) =>
        currentUser.ContextTenantId ?? currentUser.ClaimTenantId ?? currentUser.TenantId;

    internal static string ResolveContextKey(ICurrentUser currentUser) =>
        UserWorkspaceEntryPreference.NormalizeContextKey(ResolveEffectiveTenantId(currentUser));

    internal static bool IsSuperUserImmuneInContext(
        bool isSystemProtectedUser,
        bool isSuperUser,
        Guid? claimTenantId,
        bool isMembershipContext,
        Guid? effectiveTenantId,
        IReadOnlyList<Role>? scopedRoles
    )
    {
        var isPlatformSuperUser =
            !isMembershipContext
            && (isSystemProtectedUser || (isSuperUser && !claimTenantId.HasValue));

        if (isPlatformSuperUser)
            return true;

        return !isMembershipContext
            && effectiveTenantId.HasValue
            && (
                (claimTenantId.HasValue && isSuperUser)
                || (scopedRoles is not null && scopedRoles.Any(r => r.IsTenantSuperUser))
            );
    }

    internal static async Task<bool> IsWorkspaceEntryEnforcedForUserAsync(
        Guid workspaceId,
        MenuAccessEvaluationResult evaluation,
        bool isSuperUserImmune,
        IRoleWorkspaceEntryPolicyRepository? rolePolicyRepository,
        CancellationToken ct
    )
    {
        if (
            isSuperUserImmune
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
        Guid userId,
        CancellationToken ct
    )
    {
        if (navCacheStampService is not null)
            await navCacheStampService.BumpUserAsync(userId, ct);
    }

    internal static async Task TryBumpPersonalNavigationCacheAsync(
        INavigationCacheStampService? navCacheStampService,
        Guid userId,
        ILogger? logger = null
    )
    {
        if (navCacheStampService is null || userId == Guid.Empty)
            return;

        try
        {
            await navCacheStampService.BumpUserAsync(userId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(
                ex,
                "Transient navigation cache stamp bump failure for User {UserId} after committed role update.",
                userId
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

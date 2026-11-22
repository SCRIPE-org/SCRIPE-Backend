using Identity.Application.DTOs.Menu;
using Identity.Application.Services;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Partial implementation of <see cref="GetAuthorizedNavigationQueryHandler"/> for just-in-time workspace navigation builds.
/// </summary>
public sealed partial class GetAuthorizedNavigationQueryHandler
{
    private AuthorizedNavigationResponse BuildJitWorkspaceResponse(
        MenuAccessEvaluationResult evaluation,
        string workspaceKey,
        IReadOnlyDictionary<Guid, int> pinDict,
        HashSet<string> adminPermissions,
        bool bypassesPbac,
        Guid? effectiveTenantId,
        bool isSuperAdminImmune,
        AdminLandingResolutionService resolver
    )
    {
        var hasTenantContext = effectiveTenantId.HasValue;
        var targetEval = evaluation.Workspaces.FirstOrDefault(w =>
            string.Equals(w.Workspace.Key, workspaceKey, StringComparison.OrdinalIgnoreCase)
        );

        if (targetEval is null || !targetEval.IsIncludedInRail || targetEval.IsLocked)
        {
            return new AuthorizedNavigationResponse([], [], []);
        }

        var w = targetEval.Workspace;
        var rawItems = targetEval.SidebarVisibleItems.Select(e => e.Item).ToList();
        var overriddenItems = ApplyOverrides(rawItems, evaluation.OverridesByMenuItemId);
        var singleTree = BuildTree(overriddenItems, null, adminPermissions, bypassesPbac);
        var singlePruned = PruneEmptyParents(singleTree);
        var singleRoutes = ExtractRoutes(singlePruned);

        var isPinned = pinDict.TryGetValue(w.Id, out var jitOrder);
        var entry = resolver.ResolveWorkspaceEntry(
            targetEval,
            evaluation,
            hasTenantContext,
            isSuperAdminImmune,
            includeCandidateTrace: false,
            adminId: _currentUser.Id,
            effectiveTenantId: effectiveTenantId,
            isImpersonating: _currentUser.IsImpersonating,
            recordTelemetry: true
        );
        var singleGroup = new WorkspaceMenuGroup(
            _idEncryption.Encrypt(w.Id),
            w.Key,
            w.NameEn,
            w.NameAr,
            w.Icon,
            w.SortOrder,
            w.ColorHue,
            w.ColorChroma,
            w.Type.ToString(),
            singlePruned,
            singleRoutes,
            IsLocked: false,
            ContextScope: w.ContextScope.ToString(),
            HomeRoute: w.HomeRoute,
            PlatformHomeRoute: targetEval.EffectivePlatformHomeRoute,
            IsPinned: isPinned,
            PinSortOrder: isPinned ? jitOrder : null,
            AccessibleItemCount: targetEval.AccessibleVisibleItemCount,
            EffectiveHomeRoute: entry.EffectiveHomeRoute,
            EffectiveHomeSource: entry.EffectiveHomeSource,
            EffectiveHomeMenuSlug: entry.EffectiveHomeMenuSlug,
            EffectiveHomeLabelEn: entry.EffectiveHomeLabelEn,
            EffectiveHomeLabelAr: entry.EffectiveHomeLabelAr,
            IsEffectiveHomeEnforced: entry.IsEnforced,
            EnforcingRoleName: entry.EnforcingRoleName,
            LockReason: "None"
        );

        return new AuthorizedNavigationResponse(singlePruned, singleRoutes, [singleGroup]);
    }
}

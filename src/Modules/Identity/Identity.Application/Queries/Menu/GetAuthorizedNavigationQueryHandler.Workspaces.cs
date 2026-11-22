using Identity.Application.DTOs.Menu;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Partial implementation of <see cref="GetAuthorizedNavigationQueryHandler"/> building single-pass bootstrap workspace groups.
/// </summary>
public sealed partial class GetAuthorizedNavigationQueryHandler
{
    private AuthorizedNavigationResponse BuildBootstrapResponse(
        MenuAccessEvaluationResult evaluation,
        IReadOnlyDictionary<Guid, int> pinDict,
        HashSet<string> adminPermissions,
        bool bypassesPbac,
        Guid? effectiveTenantId,
        bool isSuperAdminImmune,
        AdminLandingResolutionService resolver,
        LandingResolutionDto? landing
    )
    {
        var hasTenantContext = effectiveTenantId.HasValue;
        var included = evaluation.Workspaces.Where(w => w.IsIncludedInRail).ToList();

        var defaultWorkspace =
            included.FirstOrDefault(w =>
                !w.IsLocked
                && w.Workspace.Type == WorkspaceType.Admin
                && string.IsNullOrEmpty(w.Workspace.FeatureFlag)
            ) ?? included.FirstOrDefault(w => !w.IsLocked);

        var landingWorkspace = !string.IsNullOrWhiteSpace(landing?.WorkspaceKey)
            ? included.FirstOrDefault(w =>
                !w.IsLocked
                && string.Equals(
                    w.Workspace.Key,
                    landing.WorkspaceKey,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            : null;

        var hydratedWorkspace = landingWorkspace ?? defaultWorkspace;

        IReadOnlyList<MenuItemResponse> hydratedPruned = [];
        IReadOnlyList<string> hydratedRoutes = [];

        if (hydratedWorkspace is not null)
        {
            var rawItems = hydratedWorkspace.SidebarVisibleItems.Select(e => e.Item).ToList();
            var overriddenItems = ApplyOverrides(rawItems, evaluation.OverridesByMenuItemId);
            var tree = BuildTree(overriddenItems, null, adminPermissions, bypassesPbac);
            hydratedPruned = PruneEmptyParents(tree);
            hydratedRoutes = ExtractRoutes(hydratedPruned);
        }

        var workspaceGroups = new List<WorkspaceMenuGroup>(included.Count);
        foreach (var wsEval in included)
        {
            var w = wsEval.Workspace;
            var isHydrated =
                hydratedWorkspace is not null && w.Id == hydratedWorkspace.Workspace.Id;
            var isPinned = pinDict.TryGetValue(w.Id, out var order);
            var entry = resolver.ResolveWorkspaceEntry(
                wsEval,
                evaluation,
                hasTenantContext,
                isSuperAdminImmune,
                includeCandidateTrace: false,
                adminId: _currentUser.Id,
                effectiveTenantId: effectiveTenantId,
                isImpersonating: _currentUser.IsImpersonating,
                recordTelemetry: true
            );

            workspaceGroups.Add(
                new WorkspaceMenuGroup(
                    _idEncryption.Encrypt(w.Id),
                    w.Key,
                    w.NameEn,
                    w.NameAr,
                    w.Icon,
                    w.SortOrder,
                    w.ColorHue,
                    w.ColorChroma,
                    w.Type.ToString(),
                    isHydrated ? hydratedPruned : [],
                    isHydrated ? hydratedRoutes : [],
                    IsLocked: wsEval.IsLocked,
                    ContextScope: w.ContextScope.ToString(),
                    HomeRoute: w.HomeRoute,
                    PlatformHomeRoute: wsEval.EffectivePlatformHomeRoute,
                    IsPinned: isPinned,
                    PinSortOrder: isPinned ? order : null,
                    AccessibleItemCount: wsEval.AccessibleVisibleItemCount,
                    EffectiveHomeRoute: entry.EffectiveHomeRoute,
                    EffectiveHomeSource: entry.EffectiveHomeSource,
                    EffectiveHomeMenuSlug: entry.EffectiveHomeMenuSlug,
                    EffectiveHomeLabelEn: entry.EffectiveHomeLabelEn,
                    EffectiveHomeLabelAr: entry.EffectiveHomeLabelAr,
                    IsEffectiveHomeEnforced: entry.IsEnforced,
                    EnforcingRoleName: entry.EnforcingRoleName,
                    LockReason: wsEval.LockReason ?? "None"
                )
            );
        }

        return new AuthorizedNavigationResponse(
            hydratedPruned,
            hydratedRoutes,
            workspaceGroups,
            AuthorizedRoutes: evaluation.AuthorizedRoutes,
            WorkspaceRouteMap: evaluation.WorkspaceRouteMap,
            RouteDescriptors: evaluation.RouteDescriptors,
            Landing: landing
        );
    }
}

using Identity.Application.DTOs.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Partial implementation of <see cref="GetAuthorizedNavigationQueryHandler"/> building bootstrap workspace groups.
/// </summary>
public sealed partial class GetAuthorizedNavigationQueryHandler
{
    private AuthorizedNavigationResponse BuildBootstrapResponse(
        MenuAccessEvaluationResult evaluation,
        IReadOnlyDictionary<Guid, int> pinDict,
        HashSet<string> adminPermissions,
        bool bypassesPbac
    )
    {
        var included = evaluation.Workspaces
            .Where(w => w.IsIncludedInRail)
            .ToList();

        var defaultWorkspace =
            included.FirstOrDefault(w =>
                !w.IsLocked
                && w.Workspace.Type == WorkspaceType.Admin
                && string.IsNullOrEmpty(w.Workspace.FeatureFlag)
            )
            ?? included.FirstOrDefault(w => !w.IsLocked);

        IReadOnlyList<MenuItemResponse> defaultPruned = [];
        IReadOnlyList<string> defaultRoutes = [];

        if (defaultWorkspace is not null)
        {
            var rawItems = defaultWorkspace.SidebarVisibleItems.Select(e => e.Item).ToList();
            var overriddenItems = ApplyOverrides(rawItems, evaluation.OverridesByMenuItemId);
            var defaultTree = BuildTree(overriddenItems, null, adminPermissions, bypassesPbac);
            defaultPruned = PruneEmptyParents(defaultTree);
            defaultRoutes = ExtractRoutes(defaultPruned);
        }

        var workspaceGroups = new List<WorkspaceMenuGroup>(included.Count);
        foreach (var wsEval in included)
        {
            var w = wsEval.Workspace;
            var isDefault = defaultWorkspace is not null && w.Id == defaultWorkspace.Workspace.Id;
            var isPinned = pinDict.TryGetValue(w.Id, out var order);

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
                    isDefault ? defaultPruned : [],
                    isDefault ? defaultRoutes : [],
                    IsLocked: wsEval.IsLocked,
                    ContextScope: w.ContextScope.ToString(),
                    HomeRoute: w.HomeRoute,
                    PlatformHomeRoute: wsEval.EffectivePlatformHomeRoute,
                    IsPinned: isPinned,
                    PinSortOrder: isPinned ? order : null,
                    AccessibleItemCount: wsEval.AccessibleVisibleItemCount
                )
            );
        }

        return new AuthorizedNavigationResponse(defaultPruned, defaultRoutes, workspaceGroups);
    }
}

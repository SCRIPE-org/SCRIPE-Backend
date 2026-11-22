using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Partial helper methods for <see cref="GetLandingTargetsQueryHandler"/> covering workspace eligibility,
/// scope filtering, effective home resolution, and localized breadcrumb construction.
/// </summary>
public sealed partial class GetLandingTargetsQueryHandler
{
    private static bool IsWorkspaceEligible(EvaluatedWorkspace wsEval, string scopeMode)
    {
        if (wsEval.IsLocked || !wsEval.IsIncludedInRail)
        {
            return false;
        }

        var ws = wsEval.Workspace;
        return scopeMode switch
        {
            ScopePlatformRole => ws.ContextScope != WorkspaceContextScope.TenantOnly
                && ws.Type != WorkspaceType.Module,
            ScopeTenantRole => ws.ContextScope != WorkspaceContextScope.PlatformOnly,
            _ => wsEval.AccessibleVisibleItemCount > 0,
        };
    }

    private static bool MatchesScopeFilter(EvaluatedMenuItem item, string scopeMode) =>
        scopeMode switch
        {
            ScopePlatformRole => !item.EffectiveRequiresTenantContext,
            ScopeTenantRole => !item.EffectiveRequiresPlatformContext,
            _ => true,
        };

    private static bool IsOverviewAuthorized(
        MenuAccessEvaluationResult evaluation,
        IReadOnlyDictionary<Guid, EvaluatedWorkspace> eligibleWorkspaces,
        string scopeMode
    )
    {
        var overviewItems = evaluation
            .AllEvaluatedItems.Where(e =>
                string.Equals(e.NormalizedRoute, "/overview", StringComparison.OrdinalIgnoreCase)
            )
            .ToList();

        if (overviewItems.Count == 0)
        {
            return evaluation.AuthorizedRoutes.Contains(
                "/overview",
                StringComparer.OrdinalIgnoreCase
            );
        }

        foreach (var item in overviewItems)
        {
            if (item.AccessState != MenuAccessState.Authorized)
            {
                continue;
            }

            if (item.Item.WorkspaceId is Guid wsId && !eligibleWorkspaces.ContainsKey(wsId))
            {
                continue;
            }

            if (!MatchesScopeFilter(item, scopeMode))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static string? ResolveScopedEffectiveHomeRoute(
        EvaluatedWorkspace wsEval,
        bool hasTenantContext,
        IReadOnlyList<EvaluatedMenuItem> scopedVisibleLeaves,
        IReadOnlyDictionary<Guid, TenantMenuOverride> overrides
    )
    {
        var candidate = AdminLandingResolutionService.ComputeEffectiveHomeRoute(
            wsEval,
            hasTenantContext,
            overrides
        );

        if (
            !string.IsNullOrEmpty(candidate)
            && scopedVisibleLeaves.Any(l =>
                string.Equals(l.NormalizedRoute, candidate, StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return candidate;
        }

        return scopedVisibleLeaves.FirstOrDefault()?.NormalizedRoute;
    }

    private static Dictionary<Guid, MenuItem> BuildItemLookup(
        IReadOnlyList<EvaluatedMenuItem> allEvaluatedItems
    )
    {
        var lookup = new Dictionary<Guid, MenuItem>(allEvaluatedItems.Count);
        foreach (var evaluated in allEvaluatedItems)
        {
            lookup.TryAdd(evaluated.Item.Id, evaluated.Item);
            var visited = new HashSet<Guid> { evaluated.Item.Id };
            var current = evaluated.Item.ParentMenuItem;
            while (current is not null && visited.Add(current.Id))
            {
                lookup.TryAdd(current.Id, current);
                current = current.ParentMenuItem;
            }
        }

        return lookup;
    }

    private static (string NameEn, string NameAr) ResolveEffectiveNames(
        MenuItem item,
        IReadOnlyDictionary<Guid, TenantMenuOverride> overrides
    )
    {
        if (!overrides.TryGetValue(item.Id, out var ov))
        {
            return (item.NameEn, item.NameAr);
        }

        var nameEn = !string.IsNullOrWhiteSpace(ov.NameEnOverride)
            ? ov.NameEnOverride!
            : item.NameEn;
        var nameAr = !string.IsNullOrWhiteSpace(ov.NameArOverride)
            ? ov.NameArOverride!
            : item.NameAr;
        return (nameEn, nameAr);
    }

    private static Guid? ResolveEffectiveParentId(
        MenuItem item,
        IReadOnlyDictionary<Guid, TenantMenuOverride> overrides
    )
    {
        if (overrides.TryGetValue(item.Id, out var ov) && ov.ParentMenuItemIdOverride.HasValue)
        {
            return ov.ParentMenuItemIdOverride.Value == Guid.Empty
                ? null
                : ov.ParentMenuItemIdOverride.Value;
        }

        return item.ParentMenuItemId;
    }

    private static (
        IReadOnlyList<string> BreadcrumbEn,
        IReadOnlyList<string> BreadcrumbAr
    ) BuildBreadcrumbs(
        MenuItem leafItem,
        IReadOnlyDictionary<Guid, MenuItem> itemLookup,
        IReadOnlyDictionary<Guid, TenantMenuOverride> overrides
    )
    {
        var chainEn = new List<string>();
        var chainAr = new List<string>();
        var visited = new HashSet<Guid> { leafItem.Id };

        var parentId = ResolveEffectiveParentId(leafItem, overrides);
        while (parentId is Guid currentParentId && visited.Add(currentParentId))
        {
            if (!itemLookup.TryGetValue(currentParentId, out var parentItem))
            {
                break;
            }

            var (parentNameEn, parentNameAr) = ResolveEffectiveNames(parentItem, overrides);
            chainEn.Add(parentNameEn);
            chainAr.Add(parentNameAr);
            parentId = ResolveEffectiveParentId(parentItem, overrides);
        }

        if (chainEn.Count <= 1)
        {
            return (chainEn, chainAr);
        }

        chainEn.Reverse();
        chainAr.Reverse();
        return (chainEn, chainAr);
    }
}

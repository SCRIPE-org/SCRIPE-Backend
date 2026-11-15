using Identity.Domain.Entities;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Unified menu, workspace, and route authorization evaluator implementing strict
/// ancestor cascade, RoleMenuItem non-escalation, FeatureCheckBehavior parity,
/// TenantMenuOverride sidebar separation, and complete AuthorizedRouteDescriptor emission.
/// </summary>
public sealed partial class MenuAccessEvaluator : IMenuAccessEvaluator
{
    private static readonly HashSet<string> SubscriptionManagementPermissions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "subscriptions.manage",
        "subscriptions.assign",
        "editions.assign",
        "billing.manage",
    };

    /// <inheritdoc />
    public async Task<MenuAccessEvaluationResult> EvaluateAsync(
        MenuAccessEvaluationContext context,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(context);

        var unlockedFlags = await ResolveUnlockedFeatureFlagsAsync(context, ct);
        var workspaceById = context.EnabledWorkspaces.ToDictionary(w => w.Id);
        var activeItemById = context.ActiveMenuItems.ToDictionary(m => m.Id);

        var allEvaluatedItems = new List<EvaluatedMenuItem>(context.ActiveMenuItems.Count);
        foreach (var item in context.ActiveMenuItems)
        {
            var evaluated = EvaluateMenuItem(
                item,
                context,
                workspaceById,
                activeItemById,
                unlockedFlags
            );
            if (evaluated is not null)
            {
                allEvaluatedItems.Add(evaluated);
            }
        }

        var itemsByWorkspace = allEvaluatedItems
            .Where(e => e.OwningWorkspace is not null)
            .GroupBy(e => e.OwningWorkspace!.Id)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<EvaluatedMenuItem>)g.ToList());

        var evaluatedWorkspaces = EvaluateWorkspaces(
            context,
            unlockedFlags,
            itemsByWorkspace
        );
        var evaluatedWorkspaceById = evaluatedWorkspaces.ToDictionary(w => w.Workspace.Id);

        var (authorizedRoutes, workspaceRouteMap, routeDescriptors) = BuildRouteOutputs(
            context,
            allEvaluatedItems,
            evaluatedWorkspaces
        );

        return new MenuAccessEvaluationResult(
            evaluatedWorkspaces,
            evaluatedWorkspaceById,
            allEvaluatedItems,
            authorizedRoutes,
            workspaceRouteMap,
            routeDescriptors,
            unlockedFlags,
            context.OverridesByMenuItemId
        );
    }

    private static (
        IReadOnlyList<string> AuthorizedRoutes,
        IReadOnlyDictionary<string, IReadOnlyList<string>> WorkspaceRouteMap,
        IReadOnlyList<AuthorizedRouteDescriptor> RouteDescriptors
    ) BuildRouteOutputs(
        MenuAccessEvaluationContext context,
        IReadOnlyList<EvaluatedMenuItem> evaluatedItems,
        IReadOnlyList<EvaluatedWorkspace> evaluatedWorkspaces
    )
    {
        var allItemNormalizedRoutes = new HashSet<string>(
            context.ActiveMenuItems
                .Select(m => NormalizeRoute(m.Href))
                .Where(r => r is not null)!,
            StringComparer.OrdinalIgnoreCase
        );

        var descriptorsByRoute = new Dictionary<string, AuthorizedRouteDescriptor>(
            StringComparer.OrdinalIgnoreCase
        );
        var workspaceRoutesBuilder = new Dictionary<string, HashSet<string>>(
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var evaluated in evaluatedItems)
        {
            if (string.IsNullOrEmpty(evaluated.NormalizedRoute))
            {
                continue;
            }

            var candidate = new AuthorizedRouteDescriptor(
                evaluated.NormalizedRoute,
                evaluated.AccessState,
                evaluated.OwningWorkspaceKey,
                evaluated.RequiredFeature,
                evaluated.EffectiveRequiresTenantContext
            );

            UpsertDescriptor(descriptorsByRoute, candidate);

            if (
                evaluated.AccessState == MenuAccessState.Authorized
                && !string.IsNullOrEmpty(evaluated.OwningWorkspaceKey)
            )
            {
                AddWorkspaceRoute(
                    workspaceRoutesBuilder,
                    evaluated.OwningWorkspaceKey,
                    evaluated.NormalizedRoute
                );
            }
        }

        // Only emit an un-itemed workspace landing route when the workspace itself is authorized,
        // unlocked, and has accessible items — never overriding any MenuItem's own PBAC check.
        var hasTenantContext = context.EffectiveTenantId.HasValue;
        foreach (var wsEval in evaluatedWorkspaces)
        {
            if (!wsEval.IsIncludedInRail || wsEval.IsLocked)
            {
                continue;
            }

            if (
                !context.IsSuperAdmin
                && !context.IsSystemProtectedAdmin
                && wsEval.AccessibleVisibleItemCount == 0
            )
            {
                continue;
            }

            var landingRaw = hasTenantContext
                ? wsEval.Workspace.HomeRoute
                : (wsEval.Workspace.PlatformHomeRoute ?? wsEval.Workspace.HomeRoute);
            var landingRoute = NormalizeRoute(landingRaw);
            if (
                string.IsNullOrEmpty(landingRoute)
                || allItemNormalizedRoutes.Contains(landingRoute)
            )
            {
                continue;
            }

            UpsertDescriptor(
                descriptorsByRoute,
                new AuthorizedRouteDescriptor(
                    landingRoute,
                    MenuAccessState.Authorized,
                    wsEval.Workspace.Key,
                    null,
                    wsEval.Workspace.ContextScope == WorkspaceContextScope.TenantOnly
                )
            );
            AddWorkspaceRoute(workspaceRoutesBuilder, wsEval.Workspace.Key, landingRoute);
        }

        var descriptors = descriptorsByRoute.Values
            .OrderBy(d => d.Route, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var authorizedRoutes = descriptors
            .Where(d => d.AccessState == MenuAccessState.Authorized)
            .Select(d => d.Route)
            .ToList();

        var workspaceRouteMap = workspaceRoutesBuilder
            .Where(kv => kv.Value.Count > 0)
            .ToDictionary(
                kv => kv.Key,
                kv => (IReadOnlyList<string>)kv.Value.OrderBy(r => r, StringComparer.OrdinalIgnoreCase).ToList(),
                StringComparer.OrdinalIgnoreCase
            );

        return (authorizedRoutes, workspaceRouteMap, descriptors);
    }

    private static void UpsertDescriptor(
        IDictionary<string, AuthorizedRouteDescriptor> map,
        AuthorizedRouteDescriptor candidate
    )
    {
        if (!map.TryGetValue(candidate.Route, out var existing))
        {
            map[candidate.Route] = candidate;
            return;
        }

        if (GetAccessStatePriority(candidate.AccessState) > GetAccessStatePriority(existing.AccessState))
        {
            map[candidate.Route] = candidate;
        }
    }

    private static int GetAccessStatePriority(string accessState) =>
        accessState switch
        {
            MenuAccessState.Authorized => 4,
            MenuAccessState.TenantContextRequired => 3,
            MenuAccessState.PlatformContextRequired => 2,
            MenuAccessState.FeatureDisabled => 1,
            _ => 0,
        };

    private static void AddWorkspaceRoute(
        IDictionary<string, HashSet<string>> map,
        string workspaceKey,
        string route
    )
    {
        if (!map.TryGetValue(workspaceKey, out var set))
        {
            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            map[workspaceKey] = set;
        }

        set.Add(route);
    }

    /// <summary>
    /// Normalizes a menu href into a canonical path (strips query/hash and trailing slash).
    /// </summary>
    internal static string? NormalizeRoute(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        var qIdx = trimmed.IndexOf('?');
        if (qIdx >= 0)
        {
            trimmed = trimmed[..qIdx];
        }

        var hashIdx = trimmed.IndexOf('#');
        if (hashIdx >= 0)
        {
            trimmed = trimmed[..hashIdx];
        }

        if (trimmed.Length > 1)
        {
            trimmed = trimmed.TrimEnd('/');
        }

        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}

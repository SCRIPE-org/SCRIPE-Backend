using Identity.Domain.Entities;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Combined output of the unified menu, workspace, and route access evaluator.
/// </summary>
public sealed record MenuAccessEvaluationResult(
    IReadOnlyList<EvaluatedWorkspace> Workspaces,
    IReadOnlyDictionary<Guid, EvaluatedWorkspace> WorkspaceById,
    IReadOnlyList<EvaluatedMenuItem> AllEvaluatedItems,
    IReadOnlyList<string> AuthorizedRoutes,
    IReadOnlyDictionary<string, IReadOnlyList<string>> WorkspaceRouteMap,
    IReadOnlyList<AuthorizedRouteDescriptor> RouteDescriptors,
    IReadOnlySet<string> UnlockedFeatureFlags,
    IReadOnlyDictionary<Guid, TenantMenuOverride> OverridesByMenuItemId,
    Identity.Domain.Entities.Admin? LoadedAdmin = null,
    IReadOnlyList<Identity.Domain.Entities.Role>? ScopedRoles = null,
    IReadOnlySet<string>? ActiveMenuSlugs = null,
    IReadOnlyList<Identity.Domain.Entities.RoleWorkspaceEntryPolicy>? RoleWorkspaceEntryPolicies =
        null,
    IReadOnlyList<Identity.Domain.Entities.AdminWorkspaceEntryPreference>? AdminWorkspaceEntryPreferences =
        null
);

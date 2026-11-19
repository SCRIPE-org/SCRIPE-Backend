using Identity.Domain.Entities;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Partial implementation of <see cref="MenuAccessEvaluator"/> evaluating individual menu item eligibility and visibility.
/// </summary>
public sealed partial class MenuAccessEvaluator
{
    private static readonly string[] StandardActionSuffixes =
    [
        "view",
        "create",
        "update",
        "delete",
        "manage",
    ];

    private static EvaluatedMenuItem? EvaluateMenuItem(
        MenuItem item,
        MenuAccessEvaluationContext context,
        IReadOnlyDictionary<Guid, WorkspaceEntity> workspaceById,
        IReadOnlyDictionary<Guid, MenuItem> activeItemById,
        IReadOnlySet<string> unlockedFlags
    )
    {
        // Build canonical ancestor chain from root -> ... -> item using active parent items.
        var chain = BuildAncestorChain(item, activeItemById);
        if (chain is null)
        {
            return null;
        }

        // Resolve owning workspace from item or nearest ancestor; reject if explicitly disabled.
        var owningWorkspace = ResolveOwningWorkspace(chain, workspaceById, out var workspaceValid);
        if (!workspaceValid)
        {
            return null;
        }

        // RoleMenuItem.IsVisible = false explicitly revokes access; IsVisible = true NEVER escalates.
        if (chain.Any(n => context.ExplicitlyHiddenByRole.Contains(n.Id)))
        {
            return null;
        }

        var effectivePermissions = GetEffectivePermissions(context);
        var platformViaPerm = false;

        if (
            !EvaluateChainPbac(
                context,
                owningWorkspace,
                chain,
                effectivePermissions,
                ref platformViaPerm
            )
        )
        {
            return null;
        }

        // Cascade context flags across workspace + canonical ancestors + item.
        var effectiveRequiresPlatformContext =
            owningWorkspace?.ContextScope == WorkspaceContextScope.PlatformOnly
            || chain.Any(n => n.RequiresPlatformContext)
            || platformViaPerm;

        var effectiveRequiresTenantContext =
            owningWorkspace?.ContextScope == WorkspaceContextScope.TenantOnly
            || chain.Any(n => n.RequiresTenantContext);

        // Contradictory context requirements cannot be satisfied in either context.
        if (effectiveRequiresPlatformContext && effectiveRequiresTenantContext)
        {
            return null;
        }

        // Enforce TenantScopeJson across every node in the ancestor chain.
        if (!EvaluateChainTenantScope(chain, context.EffectiveTenantId))
        {
            return null;
        }

        var accessState = DetermineAccessState(
            context,
            owningWorkspace,
            chain,
            unlockedFlags,
            effectiveRequiresPlatformContext,
            ref effectiveRequiresTenantContext,
            out var requiredFeature
        );

        if (accessState is null)
        {
            return null;
        }

        var isHiddenInSidebar = IsHiddenByMenuOverride(chain, context);
        var normalizedRoute = NormalizeRoute(item.Href);
        var actions = ResolveActions(
            item.Resource,
            effectivePermissions,
            context.IsSuperAdmin || context.IsSystemProtectedAdmin
        );

        return new EvaluatedMenuItem(
            Item: item,
            OwningWorkspace: owningWorkspace,
            OwningWorkspaceKey: owningWorkspace?.Key,
            NormalizedRoute: normalizedRoute,
            AccessState: accessState,
            RequiredFeature: requiredFeature,
            EffectiveRequiresTenantContext: effectiveRequiresTenantContext,
            EffectiveRequiresPlatformContext: effectiveRequiresPlatformContext,
            IsHiddenInSidebar: isHiddenInSidebar,
            Actions: actions
        );
    }

    private static List<MenuItem>? BuildAncestorChain(
        MenuItem item,
        IReadOnlyDictionary<Guid, MenuItem> activeItemById
    )
    {
        var reversed = new List<MenuItem>();
        var visited = new HashSet<Guid>();
        var current = item;

        while (true)
        {
            if (!visited.Add(current.Id))
            {
                return null;
            }

            reversed.Add(current);
            if (!current.ParentMenuItemId.HasValue)
            {
                break;
            }

            if (!activeItemById.TryGetValue(current.ParentMenuItemId.Value, out var parent))
            {
                return null;
            }

            current = parent;
        }

        reversed.Reverse();
        return reversed;
    }

    private static WorkspaceEntity? ResolveOwningWorkspace(
        IReadOnlyList<MenuItem> chain,
        IReadOnlyDictionary<Guid, WorkspaceEntity> workspaceById,
        out bool valid
    )
    {
        for (var i = chain.Count - 1; i >= 0; i--)
        {
            var wsId = chain[i].WorkspaceId;
            if (!wsId.HasValue)
            {
                continue;
            }

            if (workspaceById.TryGetValue(wsId.Value, out var ws))
            {
                valid = true;
                return ws;
            }

            valid = false;
            return null;
        }

        valid = true;
        return null;
    }

    private static HashSet<string> GetEffectivePermissions(MenuAccessEvaluationContext context)
    {
        var perms = new HashSet<string>(context.AdminPermissions, StringComparer.OrdinalIgnoreCase);
        if (context.ClaimTenantId.HasValue && !context.IsSystemProtectedAdmin)
        {
            perms.ExceptWith(context.PlatformOnlyPermissions);
        }

        return perms;
    }

    private static string? DetermineAccessState(
        MenuAccessEvaluationContext context,
        WorkspaceEntity? owningWorkspace,
        IReadOnlyList<MenuItem> chain,
        IReadOnlySet<string> unlockedFlags,
        bool effectiveRequiresPlatformContext,
        ref bool effectiveRequiresTenantContext,
        out string? requiredFeature
    )
    {
        requiredFeature = null;

        if (effectiveRequiresPlatformContext && context.EffectiveTenantId.HasValue)
        {
            // Tenant-bound callers can never leave their home tenant to satisfy platform context.
            if (context.ClaimTenantId.HasValue && !context.IsSystemProtectedAdmin)
            {
                return null;
            }

            return MenuAccessState.PlatformContextRequired;
        }

        var inModuleTenantContext =
            !context.EffectiveTenantId.HasValue
            && owningWorkspace?.Type == WorkspaceType.Module
            && owningWorkspace.ContextScope != WorkspaceContextScope.PlatformOnly;

        if (effectiveRequiresTenantContext || inModuleTenantContext)
        {
            if (!context.EffectiveTenantId.HasValue)
            {
                effectiveRequiresTenantContext = true;
                return MenuAccessState.TenantContextRequired;
            }
        }

        var missingFlag = FindFirstDisabledFeature(owningWorkspace, chain, unlockedFlags);
        if (missingFlag is not null)
        {
            requiredFeature = missingFlag;
            return MenuAccessState.FeatureDisabled;
        }

        return MenuAccessState.Authorized;
    }

    private static IReadOnlyList<string> ResolveActions(
        string? resource,
        IReadOnlySet<string> permissions,
        bool bypassPbac
    )
    {
        var baseResource = MenuPermissionEvaluator.GetBaseResource(resource);
        if (string.IsNullOrEmpty(baseResource))
        {
            return [];
        }

        var prefix = baseResource + ".";
        var actions = new List<string>();
        foreach (var candidate in StandardActionSuffixes)
        {
            if (bypassPbac || permissions.Contains(prefix + candidate))
            {
                actions.Add(candidate);
            }
        }

        return actions;
    }
}

using Identity.Domain.Entities;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Partial implementation of <see cref="MenuAccessEvaluator"/> resolving unlocked feature flags and workspace entitlements.
/// </summary>
public sealed partial class MenuAccessEvaluator
{
    private static async Task<HashSet<string>> ResolveUnlockedFeatureFlagsAsync(
        MenuAccessEvaluationContext context,
        CancellationToken ct
    )
    {
        var allFlags = context
            .EnabledWorkspaces.Select(w => w.FeatureFlag)
            .Concat(context.ActiveMenuItems.Select(m => m.FeatureFlag))
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => f!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var unlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (allFlags.Count == 0)
        {
            return unlocked;
        }

        // FeatureCheckBehavior parity:
        // - IsSystemProtectedAdmin always bypasses tenant feature gates.
        // - Tenantless IsSuperAdmin (!EffectiveTenantId.HasValue) bypasses feature gates.
        // - When EffectiveTenantId.HasValue, BOTH regular admins AND non-protected IsSuperAdmin
        //   must pass IFeatureChecker for every required feature flag.
        if (context.IsSystemProtectedAdmin)
        {
            unlocked.UnionWith(allFlags);
            return unlocked;
        }

        if (!context.EffectiveTenantId.HasValue)
        {
            if (context.IsSuperAdmin)
            {
                unlocked.UnionWith(allFlags);
            }

            return unlocked;
        }

        var tenantId = context.EffectiveTenantId.Value;
        var enabledFlags = await context.FeatureChecker.GetEnabledFlagsAsync(
            tenantId,
            allFlags,
            ct
        );
        if (enabledFlags is ISet<string>)
        {
            unlocked.UnionWith(enabledFlags);
            return unlocked;
        }

        // Preserve compatibility with test mocks that only stubbed IsEnabledAsync.
        foreach (var flag in allFlags)
        {
            if (await context.FeatureChecker.IsEnabledAsync(tenantId, flag, ct))
            {
                unlocked.Add(flag);
            }
        }

        return unlocked;
    }

    private static IReadOnlyList<EvaluatedWorkspace> EvaluateWorkspaces(
        MenuAccessEvaluationContext context,
        IReadOnlySet<string> unlockedFlags,
        IReadOnlyDictionary<Guid, IReadOnlyList<EvaluatedMenuItem>> itemsByWorkspace
    )
    {
        var hasTenantContext = context.EffectiveTenantId.HasValue;
        var hasPlatformBypass =
            context.IsSystemProtectedAdmin || (!hasTenantContext && context.IsSuperAdmin);
        var filteredPermissions = GetEffectivePermissions(context);

        var canManageSubscriptions =
            context.IsSystemProtectedAdmin
            || context.IsSuperAdmin
            || filteredPermissions.Any(p => SubscriptionManagementPermissions.Contains(p));

        var results = new List<EvaluatedWorkspace>(context.EnabledWorkspaces.Count);
        foreach (var ws in context.EnabledWorkspaces.OrderBy(w => w.SortOrder).ThenBy(w => w.Key))
        {
            itemsByWorkspace.TryGetValue(ws.Id, out var wsAllItems);
            wsAllItems ??= [];

            var sidebarVisible = OrderItemsInCanonicalTreeOrder(
                wsAllItems
                    .Where(e => e.AccessState == MenuAccessState.Authorized && !e.IsHiddenInSidebar)
                    .ToList(),
                context.OverridesByMenuItemId,
                wsAllItems
            );

            var accessibleVisibleCount = sidebarVisible.Count(e =>
                !string.IsNullOrEmpty(e.NormalizedRoute)
            );

            var isModuleWs = ws.Type == WorkspaceType.Module;
            var isLocked = false;
            string? lockReason = null;

            if (isModuleWs && !hasTenantContext)
            {
                isLocked = true;
                lockReason = "TenantContextRequired";
            }
            else if (
                !string.IsNullOrWhiteSpace(ws.FeatureFlag)
                && !unlockedFlags.Contains(ws.FeatureFlag)
            )
            {
                isLocked = true;
                lockReason = "SubscriptionRequired";
            }

            var includedInRail = IsWorkspaceIncludedInRail(
                ws,
                context,
                filteredPermissions,
                hasTenantContext,
                hasPlatformBypass,
                canManageSubscriptions,
                isLocked,
                lockReason,
                accessibleVisibleCount
            );

            results.Add(
                new EvaluatedWorkspace(
                    Workspace: ws,
                    IsIncludedInRail: includedInRail,
                    IsLocked: isLocked,
                    LockReason: lockReason,
                    EffectivePlatformHomeRoute: hasTenantContext ? null : ws.PlatformHomeRoute,
                    AccessibleVisibleItemCount: isLocked ? 0 : accessibleVisibleCount,
                    SidebarVisibleItems: sidebarVisible,
                    AllEvaluatedItems: wsAllItems
                )
            );
        }

        return results;
    }

    private static bool IsWorkspaceIncludedInRail(
        WorkspaceEntity ws,
        MenuAccessEvaluationContext context,
        HashSet<string> effectivePermissions,
        bool hasTenantContext,
        bool hasPlatformBypass,
        bool canManageSubscriptions,
        bool isLocked,
        string? lockReason,
        int accessibleVisibleCount
    )
    {
        var contextMatches =
            ws.ContextScope == WorkspaceContextScope.Both
            || (hasTenantContext && ws.ContextScope == WorkspaceContextScope.TenantOnly)
            || (!hasTenantContext && ws.ContextScope == WorkspaceContextScope.PlatformOnly);

        if (!contextMatches)
        {
            return false;
        }

        // Module workspaces requiring a tenant context must never appear as locked/upgrade
        // cards in Platform context (Hub or App Launcher). Direct URL navigation still gets
        // RouteDescriptors with AccessState = TenantContextRequired from MenuAccessEvaluator.Items.
        if (
            !hasTenantContext
            && isLocked
            && string.Equals(lockReason, "TenantContextRequired", StringComparison.Ordinal)
        )
        {
            return false;
        }

        if (isLocked && !canManageSubscriptions)
        {
            return false;
        }

        if (!isLocked && !string.IsNullOrWhiteSpace(ws.RequiredPermission))
        {
            if (
                context.ClaimTenantId.HasValue
                && !context.IsSystemProtectedAdmin
                && RequiresPlatformOnlyPermission(
                    ws.RequiredPermission,
                    context.AdminPermissions,
                    effectivePermissions,
                    context.PlatformOnlyPermissions
                )
            )
            {
                return false;
            }

            if (
                !context.IsSuperAdmin
                && !context.IsSystemProtectedAdmin
                && !MenuPermissionEvaluator.HasResourceViewPermission(
                    ws.RequiredPermission,
                    effectivePermissions
                )
            )
            {
                return false;
            }
        }

        if (
            !isLocked
            && !context.IsSuperAdmin
            && !context.IsSystemProtectedAdmin
            && !hasPlatformBypass
            && accessibleVisibleCount == 0
        )
        {
            return false;
        }

        return true;
    }
}

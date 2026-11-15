using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Workspace resolution and hub navigation helpers for <see cref="GetAuthorizedNavigationQueryHandler"/>.
/// </summary>
public sealed partial class GetAuthorizedNavigationQueryHandler
{
    private async Task<AuthorizedNavigationResponse> BuildInitialWorkspaceNavigationAsync(
        List<Identity.Domain.Entities.MenuItem> visibleItems,
        HashSet<string> adminPermissions,
        Guid? adminTenantId,
        bool isSuperAdmin,
        Dictionary<Guid, int> pinDict,
        CancellationToken ct
    )
    {
        var workspaces = await _workspaceRepository.GetAllEnabledAsync(ct);

        // Sort deterministically so the "first" workspace is always the admin workspace
        var ordered = workspaces.OrderBy(w => w.SortOrder).ThenBy(w => w.Key).ToList();

        // ── Context Scope Filtering ───────────────────────────────────────────────────
        // Only return workspaces appropriate for the current context:
        //   Platform (no tenant): Both + PlatformOnly (+ TenantOnly module workspaces if billing-capable admin)
        //   Tenant (drilled/native): Both + TenantOnly
        var hasTenantContext = adminTenantId.HasValue;
        var canManageSubscriptions =
            isSuperAdmin
            || adminPermissions.Any(p => SubscriptionManagementPermissions.Contains(p));

        var contextFiltered = ordered
            .Where(w =>
                w.ContextScope == Identity.Domain.Entities.WorkspaceContextScope.Both
                || (
                    hasTenantContext
                    && w.ContextScope
                        == Identity.Domain.Entities.WorkspaceContextScope.TenantOnly
                )
                || (
                    !hasTenantContext
                    && w.ContextScope
                        == Identity.Domain.Entities.WorkspaceContextScope.PlatformOnly
                )
                || (
                    !hasTenantContext
                    && w.ContextScope
                        == Identity.Domain.Entities.WorkspaceContextScope.TenantOnly
                    && w.Type == Identity.Domain.Entities.WorkspaceType.Module
                    && canManageSubscriptions
                )
            )
            .ToList();

        // ── Pre-compute module unlock status (async) ──────────────────────────────
        var moduleWorkspaces = contextFiltered
            .Where(w =>
                w.Type == Identity.Domain.Entities.WorkspaceType.Module
                && !string.IsNullOrEmpty(w.FeatureFlag)
            )
            .ToList();

        // Resolve module unlock status from Entitlements-owned feature definitions only.
        var unlockedFlags = await ResolveEnabledFeatureFlagsAsync(
            moduleWorkspaces.Select(w => w.FeatureFlag),
            adminTenantId,
            isSuperAdmin,
            ct
        );

        // The default workspace is the first Admin-type workspace with no FeatureFlag.
        // Fall back to first workspace if none found.
        var adminWorkspaces = contextFiltered
            .Where(w => w.Type == Identity.Domain.Entities.WorkspaceType.Admin)
            .ToList();
        var defaultWorkspace =
            adminWorkspaces.FirstOrDefault(w => string.IsNullOrEmpty(w.FeatureFlag))
            ?? adminWorkspaces.FirstOrDefault()
            ?? contextFiltered.FirstOrDefault();

        if (defaultWorkspace is null)
            return new AuthorizedNavigationResponse([], [], []);

        // ── Build menu only for the default workspace ────────────────────────────
        var defaultWorkspaceItems = visibleItems
            .Where(m =>
                m.WorkspaceId == defaultWorkspace.Id || m.WorkspaceId is null // legacy items with no workspace FK
            )
            .ToList();

        var defaultTree = BuildTree(
            defaultWorkspaceItems,
            null,
            adminPermissions,
            isSuperAdmin
        );
        var defaultPruned = PruneEmptyParents(defaultTree);
        var defaultRoutes = ExtractRoutes(defaultPruned);

        // ── Build WorkspaceGroups with 5-Gate Pipeline ────────────────────────────
        var workspaceGroups = new List<WorkspaceMenuGroup>();

        foreach (var w in contextFiltered)
        {
            var isModuleWs = w.Type == Identity.Domain.Entities.WorkspaceType.Module;

            // ── Gate 3: FeatureFlag (licensing) ──────────────────────────────────
            bool isLocked;
            if (!isModuleWs)
            {
                isLocked = false;
            }
            else if (!hasTenantContext)
            {
                isLocked = true;
            }
            else if (string.IsNullOrEmpty(w.FeatureFlag))
            {
                isLocked = false;
            }
            else
            {
                isLocked = !unlockedFlags.Contains(w.FeatureFlag);
            }

            // Gate 3 visibility: locked workspaces only shown to billing-capable admins
            if (isLocked && !canManageSubscriptions)
                continue; // Hide locked workspaces from operators

            // ── Gate 4: Explicit RequiredPermission ──────────────────────────────
            if (!isSuperAdmin && !string.IsNullOrEmpty(w.RequiredPermission))
            {
                if (!adminPermissions.Contains(w.RequiredPermission))
                    continue; // Skip — admin lacks explicit workspace permission
            }

            // ── Gate 5: Auto-Compute (menu item access) ─────────────────────────
            var accessibleItemCount = 0;
            if (!isLocked)
            {
                var wsItems = visibleItems.Where(m => m.WorkspaceId == w.Id).ToList();

                // Only count LEAF items (those with a navigable Href) to match
                // the JIT path's CountAllMenuItems(pruned) and GetAuthorizedWorkspaces.
                var leafItems = wsItems.Where(m => !string.IsNullOrEmpty(m.Href)).ToList();

                if (isSuperAdmin)
                {
                    // SuperAdmin has access to everything — count leaf items
                    accessibleItemCount = leafItems.Count;
                }
                else
                {
                    accessibleItemCount = leafItems.Count(m =>
                        string.IsNullOrEmpty(m.Resource)
                        || MenuPermissionEvaluator.HasResourceViewPermission(
                            m.Resource,
                            adminPermissions
                        )
                    );
                    if (accessibleItemCount == 0)
                        continue; // Skip — zero accessible menu items in this workspace
                }
            }

            // Menu items / routes are only populated for unlocked workspaces
            IReadOnlyList<MenuItemResponse> wsMenuItems = [];
            IReadOnlyList<string> wsRoutes = [];

            if (!isLocked && w.Id == defaultWorkspace.Id)
            {
                wsMenuItems = defaultPruned;
                wsRoutes = defaultRoutes;
            }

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
                    wsMenuItems,
                    wsRoutes,
                    IsLocked: isLocked,
                    ContextScope: w.ContextScope.ToString(),
                    HomeRoute: w.HomeRoute,
                    PlatformHomeRoute: w.PlatformHomeRoute,
                    IsPinned: pinDict.ContainsKey(w.Id),
                    PinSortOrder: pinDict.TryGetValue(w.Id, out var order) ? order : null,
                    AccessibleItemCount: accessibleItemCount
                )
            );
        }

        return new AuthorizedNavigationResponse(defaultPruned, defaultRoutes, workspaceGroups);
    }
}

using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Workspace gate evaluation and stub projection helpers for <see cref="GetAuthorizedWorkspacesQueryHandler"/>.
/// </summary>
public sealed partial class GetAuthorizedWorkspacesQueryHandler
{
    private async Task<HashSet<string>> ResolveUnlockedFlagsAsync(
        List<Identity.Domain.Entities.Workspace> contextFiltered,
        bool isSuperAdmin,
        bool hasTenantContext,
        Guid? adminTenantId,
        CancellationToken ct
    )
    {
        // ── Gate 3 prep: Pre-compute module unlock status ──────────────────────────────
        var moduleWorkspaces = contextFiltered
            .Where(w =>
                w.Type == Identity.Domain.Entities.WorkspaceType.Module
                && !string.IsNullOrEmpty(w.FeatureFlag)
            )
            .ToList();

        var unlockedFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (isSuperAdmin)
        {
            unlockedFlags.UnionWith(moduleWorkspaces.Select(w => w.FeatureFlag!));
        }
        else if (hasTenantContext)
        {
            foreach (var mw in moduleWorkspaces)
            {
                var flag = mw.FeatureFlag!;
                if (await _featureChecker.IsEnabledAsync(adminTenantId!.Value, flag, ct))
                    unlockedFlags.Add(flag);
            }
        }

        return unlockedFlags;
    }

    private WorkspaceStub? BuildWorkspaceStub(
        Identity.Domain.Entities.Workspace w,
        bool hasTenantContext,
        bool isSuperAdmin,
        bool canManageSubscriptions,
        HashSet<string> unlockedFlags,
        HashSet<string> adminPermissions,
        IReadOnlyList<Identity.Domain.Entities.MenuItem> allMenuItems,
        Dictionary<Guid, int> pinDict
    )
    {
        var isModuleWs = w.Type == Identity.Domain.Entities.WorkspaceType.Module;

        // ── Gate 3: FeatureFlag (licensing) ─────────────────────────────────────
        bool isLocked;
        var lockReason = "None";
        if (!isModuleWs)
        {
            isLocked = false;
        }
        else if (!hasTenantContext)
        {
            isLocked = true;
            lockReason = "TenantContextRequired";
        }
        else if (string.IsNullOrEmpty(w.FeatureFlag))
        {
            isLocked = false;
        }
        else
        {
            isLocked = !unlockedFlags.Contains(w.FeatureFlag);
            if (isLocked)
            {
                lockReason = "SubscriptionRequired";
            }
        }

        // Gate 3 visibility: locked workspaces only shown to billing-capable admins
        if (isLocked && !canManageSubscriptions)
            return null; // Hide locked workspaces from operators — they can't upgrade

        // ── Gate 4: Explicit RequiredPermission ─────────────────────────────────
        if (!isSuperAdmin && !string.IsNullOrEmpty(w.RequiredPermission))
        {
            if (!adminPermissions.Contains(w.RequiredPermission))
                return null; // Skip — admin lacks explicit workspace permission
        }

        // ── Gate 5: Auto-Compute (menu item access) ────────────────────────────
        // For unlocked workspaces, check that the admin has ≥ 1 permission for any
        // menu item inside the workspace. Locked workspaces skip this (no menu items).
        var accessibleItemCount = 0;
        if (!isLocked)
        {
            var wsMenuItems = allMenuItems.Where(m => m.WorkspaceId == w.Id).ToList();

            // Only count LEAF items (those with a navigable Href) to match
            // the JIT path's CountAllMenuItems(pruned) which excludes structural
            // group headers. This prevents visible count flicker on Hub cards.
            var leafItems = wsMenuItems.Where(m => !string.IsNullOrEmpty(m.Href)).ToList();

            if (isSuperAdmin)
            {
                // SuperAdmin has access to everything — count leaf items
                accessibleItemCount = leafItems.Count;
            }
            else
            {
                accessibleItemCount = leafItems.Count(m =>
                    string.IsNullOrEmpty(m.Resource)
                    || // No resource = always visible
                    MenuPermissionEvaluator.HasResourceViewPermission(
                        m.Resource,
                        adminPermissions
                    )
                );
                if (accessibleItemCount == 0)
                    return null; // Skip — zero accessible menu items in this workspace
            }
        }

        return new WorkspaceStub(
            WorkspaceId: _idEncryption.Encrypt(w.Id),
            WorkspaceKey: w.Key,
            WorkspaceNameEn: w.NameEn,
            WorkspaceNameAr: w.NameAr,
            WorkspaceIcon: w.Icon,
            WorkspaceSortOrder: w.SortOrder,
            ColorHue: w.ColorHue,
            ColorChroma: w.ColorChroma,
            WorkspaceType: w.Type.ToString(),
            IsLocked: isLocked,
            ContextScope: w.ContextScope.ToString(),
            HomeRoute: w.HomeRoute,
            PlatformHomeRoute: w.PlatformHomeRoute,
            IsPinned: pinDict.ContainsKey(w.Id),
            PinSortOrder: pinDict.TryGetValue(w.Id, out var order) ? order : null,
            AccessibleItemCount: accessibleItemCount,
            LockReason: lockReason
        );
    }
}

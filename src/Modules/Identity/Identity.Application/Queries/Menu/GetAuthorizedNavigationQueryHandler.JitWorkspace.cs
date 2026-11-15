using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Just-in-time single-workspace navigation resolution helpers for <see cref="GetAuthorizedNavigationQueryHandler"/>.
/// </summary>
public sealed partial class GetAuthorizedNavigationQueryHandler
{
    private async Task<AuthorizedNavigationResponse> BuildJitWorkspaceNavigationAsync(
        string workspaceKey,
        List<Identity.Domain.Entities.MenuItem> visibleItems,
        HashSet<string> adminPermissions,
        Guid? adminTenantId,
        bool isSuperAdmin,
        Dictionary<Guid, int> pinDict,
        CancellationToken ct
    )
    {
        var targetWorkspace = await _workspaceRepository.GetByKeyAsync(workspaceKey, ct);
        if (targetWorkspace is null)
        {
            return new AuthorizedNavigationResponse([], [], []);
        }

        // Block JIT fetch for locked workspaces (defense in depth — frontend should not request these).
        // Check 1: No tenant context → all Module workspaces are locked, no exceptions —
        // a platform admin (SuperAdmin included) only gets a tenant's modules by actually
        // drilling into that tenant.
        var hasTenantContextJit = adminTenantId.HasValue;
        var isModuleWsJit = targetWorkspace.Type == Identity.Domain.Entities.WorkspaceType.Module;
        if (isModuleWsJit && !hasTenantContextJit)
        {
            return new AuthorizedNavigationResponse([], [], []);
        }

        // Check 2: FeatureFlag — use Entitlements feature resolution.
        if (!string.IsNullOrEmpty(targetWorkspace.FeatureFlag))
        {
            var isUnlocked = await IsModuleUnlockedAsync(
                targetWorkspace.FeatureFlag,
                adminTenantId,
                ct
            );
            if (!isUnlocked)
                return new AuthorizedNavigationResponse([], [], []);
        }

        // ── JIT Gate 4: Explicit RequiredPermission ──────────────────────────────
        if (!isSuperAdmin && !string.IsNullOrEmpty(targetWorkspace.RequiredPermission))
        {
            if (!adminPermissions.Contains(targetWorkspace.RequiredPermission))
                return new AuthorizedNavigationResponse([], [], []);
        }

        var workspaceItems = visibleItems
            .Where(m => m.WorkspaceId == targetWorkspace.Id)
            .ToList();

        var singleTree = BuildTree(workspaceItems, null, adminPermissions, isSuperAdmin);
        var singlePruned = PruneEmptyParents(singleTree);
        var singleRoutes = ExtractRoutes(singlePruned);

        // ── JIT Gate 5: Auto-Compute — reject if zero accessible items ──────────
        if (!isSuperAdmin && singlePruned.Count == 0)
            return new AuthorizedNavigationResponse([], [], []);

        var singleGroup = new WorkspaceMenuGroup(
            _idEncryption.Encrypt(targetWorkspace.Id),
            targetWorkspace.Key,
            targetWorkspace.NameEn,
            targetWorkspace.NameAr,
            targetWorkspace.Icon,
            targetWorkspace.SortOrder,
            targetWorkspace.ColorHue,
            targetWorkspace.ColorChroma,
            targetWorkspace.Type.ToString(),
            singlePruned,
            singleRoutes,
            IsLocked: false,
            ContextScope: targetWorkspace.ContextScope.ToString(),
            HomeRoute: targetWorkspace.HomeRoute,
            PlatformHomeRoute: targetWorkspace.PlatformHomeRoute,
            IsPinned: pinDict.ContainsKey(targetWorkspace.Id),
            PinSortOrder: pinDict.TryGetValue(targetWorkspace.Id, out var jitOrder)
                ? jitOrder
                : null,
            AccessibleItemCount: CountAllMenuItems(singlePruned)
        );

        return new AuthorizedNavigationResponse(singlePruned, singleRoutes, [singleGroup]);
    }
}

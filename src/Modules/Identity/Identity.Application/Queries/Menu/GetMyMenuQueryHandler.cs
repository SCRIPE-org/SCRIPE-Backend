// FILE-EXCEPTION: file length
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Executes read operations to resolve the <see cref="GetMyMenu"/> query.
/// Queries the database using read-only optimization filters (AsNoTracking) to fetch specific detailed fields without tracking overhead.
/// </summary>
public sealed class GetMyMenuQueryHandler : IRequestHandler<GetMyMenuQuery, Result<MyMenuResponse>>
{
    // Permissions that indicate the admin can manage subscriptions/upgrades.
    // Only admins with one of these see locked (unlicensed) workspaces.
    private static readonly HashSet<string> SubscriptionManagementPermissions = new(StringComparer.OrdinalIgnoreCase)
    {
        "subscriptions.manage",
        "subscriptions.assign",
        "editions.assign",
        "billing.manage",
    };

    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IRoleMenuItemRepository _roleMenuItemRepository;
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminWorkspacePinRepository _pinRepository;

    public GetMyMenuQueryHandler(
        IMenuItemRepository menuItemRepository,
        IRoleMenuItemRepository roleMenuItemRepository,
        ITenantMenuOverrideRepository overrideRepository,
        IAdminRepository adminRepository,
        IWorkspaceRepository workspaceRepository,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IIdEncryptionService idEncryption,
        IAdminWorkspacePinRepository pinRepository
    )
    {
        _menuItemRepository = menuItemRepository;
        _roleMenuItemRepository = roleMenuItemRepository;
        _overrideRepository = overrideRepository;
        _adminRepository = adminRepository;
        _workspaceRepository = workspaceRepository;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _idEncryption = idEncryption;
        _pinRepository = pinRepository;
    }

    public async Task<Result<MyMenuResponse>> Handle(GetMyMenuQuery request, CancellationToken ct)
    {
        // 1. Get all active menu items
        var allMenuItems = await _menuItemRepository.GetAllActiveAsync(ct);

        // 2. Get admin's permissions as HashSet for fast lookup
        var adminPermissions = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var adminTenantId = _currentUser.TenantId;
        var isSuperAdmin = _currentUser.IsSuperAdmin;

        // 3. Get role-level menu visibility overrides
        var roleIds = new List<Guid>();
        if (_currentUser.Id.HasValue)
        {
            roleIds = await _adminRepository.GetRoleIdsForAdminAsync(_currentUser.Id.Value, ct);
        }

        var roleMenuItems =
            roleIds.Count > 0 ? await _roleMenuItemRepository.GetByRoleIdsAsync(roleIds, ct) : [];

        var explicitlyVisible = roleMenuItems
            .Where(rm => rm.IsVisible)
            .Select(rm => rm.MenuItemId)
            .ToHashSet();
        var explicitlyHidden = roleMenuItems
            .Where(rm => !rm.IsVisible)
            .Select(rm => rm.MenuItemId)
            .ToHashSet();
        explicitlyHidden.ExceptWith(explicitlyVisible);

        // Pre-compute enabled feature flags for menu items
        var menuFeatureFlags = allMenuItems
            .Where(m => !string.IsNullOrEmpty(m.FeatureFlag))
            .Select(m => m.FeatureFlag)
            .Distinct();

        var enabledFeatureFlags = await ResolveEnabledFeatureFlagsAsync(
            menuFeatureFlags,
            adminTenantId,
            isSuperAdmin,
            ct);

        // 4. Filter by permissions, tenant scope, and role visibility
        var visibleItems = allMenuItems
            .Where(m =>
                IsVisible(
                    m,
                    adminPermissions,
                    adminTenantId,
                    isSuperAdmin,
                    explicitlyVisible,
                    explicitlyHidden,
                    enabledFeatureFlags
                )
            )
            .ToList();

        // 5. Resolve tenant/user overrides
        var overrides = await _overrideRepository.GetResolvedOverridesAsync(
            _currentUser.Id,
            adminTenantId,
            ct
        );
        var resolvedOverrides = ResolveOverrides(overrides);
        visibleItems = ApplyOverrides(visibleItems, resolvedOverrides);

        // â”€â”€ Fetch Pins â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        IReadOnlyList<Identity.Domain.Entities.AdminWorkspacePin> pins =
            Array.Empty<Identity.Domain.Entities.AdminWorkspacePin>();
        if (_currentUser.Id is Guid pinAdminId)
            pins = await _pinRepository.GetByAdminIdAsync(pinAdminId, adminTenantId, ct);
        var pinDict = pins.ToDictionary(p => p.WorkspaceId, p => p.SortOrder);
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

        // â”€â”€ JIT Workspace path (no WorkspaceKey) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        // Returns ONLY the default (admin) workspace's menu tree.
        // Module workspace menus are NOT loaded here â€” they are fetched on demand
        // via GET /Menus/my?workspace={key} when the user navigates to that module.
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        if (request.WorkspaceKey is null)
        {
            var workspaces = await _workspaceRepository.GetAllEnabledAsync(ct);

            // Sort deterministically so the "first" workspace is always the admin workspace
            var ordered = workspaces.OrderBy(w => w.SortOrder).ThenBy(w => w.Key).ToList();

            // â”€â”€ Context Scope Filtering â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
            // Only return workspaces appropriate for the current context:
            //   Platform (no tenant): Both + PlatformOnly
            //   Tenant (drilled/native): Both + TenantOnly
            var hasTenantContext = adminTenantId.HasValue;
            var contextFiltered = ordered.Where(w =>
                w.ContextScope == Identity.Domain.Entities.WorkspaceContextScope.Both ||
                (hasTenantContext && w.ContextScope == Identity.Domain.Entities.WorkspaceContextScope.TenantOnly) ||
                (!hasTenantContext && w.ContextScope == Identity.Domain.Entities.WorkspaceContextScope.PlatformOnly)
            ).ToList();

            // â”€â”€ Pre-compute module unlock status (async) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
            var moduleWorkspaces = contextFiltered
                .Where(w => w.Type == Identity.Domain.Entities.WorkspaceType.Module
                            && !string.IsNullOrEmpty(w.FeatureFlag))
                .ToList();

            // Resolve module unlock status from Entitlements-owned feature definitions only.
            var unlockedFlags = await ResolveEnabledFeatureFlagsAsync(
                moduleWorkspaces.Select(w => w.FeatureFlag),
                adminTenantId,
                isSuperAdmin,
                ct);

            // The default workspace is the first Admin-type workspace with no FeatureFlag.
            // Fall back to first workspace if none found.
            var adminWorkspaces = contextFiltered.Where(w => w.Type == Identity.Domain.Entities.WorkspaceType.Admin).ToList();
            var defaultWorkspace =
                adminWorkspaces.FirstOrDefault(w => string.IsNullOrEmpty(w.FeatureFlag))
                ?? adminWorkspaces.FirstOrDefault()
                ?? contextFiltered.FirstOrDefault();

            if (defaultWorkspace is null)
                return new MyMenuResponse([], [], []);

            // â”€â”€ Build menu only for the default workspace â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
            var defaultWorkspaceItems = visibleItems
                .Where(m =>
                    m.WorkspaceId == defaultWorkspace.Id
                    || m.WorkspaceId is null          // legacy items with no workspace FK
                )
                .ToList();

            var defaultTree = BuildTree(defaultWorkspaceItems, null, adminPermissions, isSuperAdmin);
            var defaultPruned = PruneEmptyParents(defaultTree);
            var defaultRoutes = ExtractRoutes(defaultPruned);

            // â”€â”€ Build WorkspaceGroups with 5-Gate Pipeline â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
            // Can this admin manage subscriptions? (determines locked workspace visibility)
            var canManageSubscriptions = isSuperAdmin
                || adminPermissions.Any(p => SubscriptionManagementPermissions.Contains(p));

            var workspaceGroups = new List<WorkspaceMenuGroup>();

            foreach (var w in contextFiltered)
            {
                var isModuleWs = w.Type == Identity.Domain.Entities.WorkspaceType.Module;

                // â”€â”€ Gate 3: FeatureFlag (licensing) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                bool isLocked;
                if (!isModuleWs)
                {
                    isLocked = false;
                }
                else if (!hasTenantContext && !isSuperAdmin)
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

                // â”€â”€ Gate 4: Explicit RequiredPermission â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                if (!isSuperAdmin && !string.IsNullOrEmpty(w.RequiredPermission))
                {
                    if (!adminPermissions.Contains(w.RequiredPermission))
                        continue; // Skip â€” admin lacks explicit workspace permission
                }

                // â”€â”€ Gate 5: Auto-Compute (menu item access) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
                var accessibleItemCount = 0;
                if (!isLocked)
                {
                    var wsItems = visibleItems.Where(m => m.WorkspaceId == w.Id).ToList();

                    // Only count LEAF items (those with a navigable Href) to match
                    // the JIT path's CountAllMenuItems(pruned) and GetMyWorkspaces.
                    var leafItems = wsItems.Where(m => !string.IsNullOrEmpty(m.Href)).ToList();

                    if (isSuperAdmin)
                    {
                        // SuperAdmin has access to everything â€” count leaf items
                        accessibleItemCount = leafItems.Count;
                    }
                    else
                    {
                        accessibleItemCount = leafItems.Count(m =>
                            string.IsNullOrEmpty(m.Resource) ||
                            adminPermissions.Contains($"{m.Resource}.view")
                        );
                        if (accessibleItemCount == 0)
                            continue; // Skip â€” zero accessible menu items in this workspace
                    }
                }

                // Menu items / routes are only populated for unlocked workspaces
                IReadOnlyList<MenuItemResponse> wsMenuItems = [];
                IReadOnlyList<string> wsRoutes = [];

                if (!isLocked)
                {
                    if (w.Id == defaultWorkspace.Id)
                    {
                        wsMenuItems = defaultPruned;
                        wsRoutes = defaultRoutes;
                    }
                    // Other unlocked workspaces are JIT-loaded when the user navigates to them
                }

                workspaceGroups.Add(new WorkspaceMenuGroup(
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
                ));
            }

            return new MyMenuResponse(defaultPruned, defaultRoutes, workspaceGroups);
        }

        var targetWorkspace = await _workspaceRepository.GetByKeyAsync(request.WorkspaceKey, ct);
        if (targetWorkspace is null)
        {
            return new MyMenuResponse([], [], []);
        }

        // Block JIT fetch for locked workspaces (defense in depth â€” frontend should not request these).
        // Check 1: No tenant context â†’ all Module workspaces are locked (superadmin exempt â€” see IsVisible above).
        var hasTenantContextJit = _currentUser.TenantId.HasValue;
        var isModuleWsJit = targetWorkspace.Type == Identity.Domain.Entities.WorkspaceType.Module;
        if (isModuleWsJit && !hasTenantContextJit && !isSuperAdmin)
        {
            return new MyMenuResponse([], [], []);
        }

        // Check 2: FeatureFlag — use Entitlements feature resolution.
        if (!string.IsNullOrEmpty(targetWorkspace.FeatureFlag))
        {
            var isUnlocked = await IsModuleUnlockedAsync(targetWorkspace.FeatureFlag, _currentUser.TenantId, ct);
            if (!isUnlocked)
                return new MyMenuResponse([], [], []);
        }

        // â”€â”€ JIT Gate 4: Explicit RequiredPermission â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        if (!isSuperAdmin && !string.IsNullOrEmpty(targetWorkspace.RequiredPermission))
        {
            if (!adminPermissions.Contains(targetWorkspace.RequiredPermission))
                return new MyMenuResponse([], [], []);
        }

        visibleItems = visibleItems
            .Where(m => m.WorkspaceId == targetWorkspace.Id)
            .ToList();

        var singleTree = BuildTree(visibleItems, null, adminPermissions, isSuperAdmin);
        var singlePruned = PruneEmptyParents(singleTree);
        var singleRoutes = ExtractRoutes(singlePruned);

        // â”€â”€ JIT Gate 5: Auto-Compute â€” reject if zero accessible items â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        if (!isSuperAdmin && singlePruned.Count == 0)
            return new MyMenuResponse([], [], []);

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
            PinSortOrder: pinDict.TryGetValue(targetWorkspace.Id, out var jitOrder) ? jitOrder : null,
            AccessibleItemCount: CountAllMenuItems(singlePruned)
        );

        return new MyMenuResponse(singlePruned, singleRoutes, [singleGroup]);
    }

    private async Task<HashSet<string>> ResolveEnabledFeatureFlagsAsync(
        IEnumerable<string?> featureFlags,
        Guid? tenantId,
        bool isSuperAdmin,
        CancellationToken ct)
    {
        var flags = featureFlags
            .Where(flag => !string.IsNullOrWhiteSpace(flag))
            .Select(flag => flag!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (flags.Count == 0)
            return enabled;

        if (isSuperAdmin)
        {
            enabled.UnionWith(flags);
            return enabled;
        }

        if (!tenantId.HasValue)
            return enabled;

        foreach (var flag in flags)
        {
            if (await _featureChecker.IsEnabledAsync(tenantId.Value, flag, ct))
                enabled.Add(flag);
        }

        return enabled;
    }
    private bool IsVisible(
        Identity.Domain.Entities.MenuItem item,
        HashSet<string> permissions,
        Guid? adminTenantId,
        bool isSuperAdmin,
        HashSet<Guid> explicitlyVisible,
        HashSet<Guid> explicitlyHidden,
        HashSet<string> enabledFeatureFlags
    )
    {
        if (item.RequiresTenantContext && !adminTenantId.HasValue)
            return false;

        if (item.RequiresPlatformContext && adminTenantId.HasValue)
            return false;

        if (isSuperAdmin)
            return true;

        if (explicitlyHidden.Contains(item.Id))
            return false;

        if (explicitlyVisible.Contains(item.Id))
            return true;

        if (!string.IsNullOrEmpty(item.FeatureFlag) && !enabledFeatureFlags.Contains(item.FeatureFlag))
            return false;

        if (!string.IsNullOrEmpty(item.Resource))
        {
            var viewPermission = $"{item.Resource}.view";
            if (!permissions.Contains(viewPermission))
                return false;
        }

        if (!string.IsNullOrEmpty(item.TenantScopeJson))
        {
            try
            {
                var scopedTenants = JsonSerializer.Deserialize<List<Guid>>(item.TenantScopeJson);
                if (scopedTenants != null && scopedTenants.Count > 0)
                {
                    if (!adminTenantId.HasValue)
                        return false;
                    if (!scopedTenants.Contains(adminTenantId.Value))
                        return false;
                }
            }
            catch
            {
                // Invalid JSON, treat as no scope
            }
        }

        return true;
    }

    private List<MenuItemResponse> BuildTree(
        List<Identity.Domain.Entities.MenuItem> items,
        Guid? parentId,
        HashSet<string> permissions,
        bool isSuperAdmin
    )
    {
        return items
            .Where(m => m.ParentMenuItemId == parentId)
            .OrderBy(m => m.Order)
            .Select(m => new MenuItemResponse(
                _idEncryption.Encrypt(m.Id),
                m.Slug,
                m.NameEn,
                m.NameAr,
                m.Href,
                m.Icon,
                m.Order,
                m.Resource,
                ResolveActions(m.Resource, permissions, isSuperAdmin),
                BuildTree(items, m.Id, permissions, isSuperAdmin)
            ))
            .ToList();
    }

    private ActionsDto? ResolveActions(
        string? resource,
        HashSet<string> permissions,
        bool isSuperAdmin
    )
    {
        if (string.IsNullOrEmpty(resource))
            return null;

        if (isSuperAdmin)
            return new ActionsDto(true, true, true, true);

        return new ActionsDto(
            CanView: permissions.Contains($"{resource}.view"),
            CanCreate: permissions.Contains($"{resource}.create"),
            CanUpdate: permissions.Contains($"{resource}.update"),
            CanDelete: permissions.Contains($"{resource}.delete")
        );
    }

    private List<MenuItemResponse> PruneEmptyParents(List<MenuItemResponse> items)
    {
        return items
            .Where(m => !string.IsNullOrEmpty(m.Href) || m.Children.Count > 0)
            .Select(m => m with { Children = PruneEmptyParents(m.Children.ToList()) })
            .Where(m => !string.IsNullOrEmpty(m.Href) || m.Children.Count > 0)
            .ToList();
    }

    /// <summary>
    /// Recursively counts all menu items in a tree (parents + children at all levels).
    /// Used for AccessibleItemCount to give a consistent flat count
    /// regardless of whether the menu was loaded from initial or JIT path.
    /// </summary>
    private static int CountAllMenuItems(IReadOnlyList<MenuItemResponse> items)
    {
        var count = 0;
        foreach (var item in items)
        {
            count++;
            count += CountAllMenuItems(item.Children);
        }
        return count;
    }

    private List<string> ExtractRoutes(IEnumerable<MenuItemResponse> items)
    {
        var routes = new List<string>();
        foreach (var item in items)
        {
            if (!string.IsNullOrEmpty(item.Href))
                routes.Add(item.Href);
            routes.AddRange(ExtractRoutes(item.Children));
        }
        return routes;
    }

    private static Dictionary<Guid, Identity.Domain.Entities.TenantMenuOverride> ResolveOverrides(
        IReadOnlyList<Identity.Domain.Entities.TenantMenuOverride> overrides
    )
    {
        var result = new Dictionary<Guid, Identity.Domain.Entities.TenantMenuOverride>();
        var grouped = overrides.GroupBy(o => o.MenuItemId);
        foreach (var group in grouped)
        {
            var winner = group.OrderBy(o => o.Scope).First();
            result[group.Key] = winner;
        }
        return result;
    }

    /// <summary>
    /// Resolves workspace unlocks from Entitlements-owned feature definitions only.
    /// When Entitlements is absent, the registered NoOpFeatureChecker keeps module hosts usable.
    /// </summary>
    private async Task<bool> IsModuleUnlockedAsync(
        string featureFlag,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (_currentUser.IsSuperAdmin)
            return true;

        return tenantId.HasValue
            && await _featureChecker.IsEnabledAsync(tenantId.Value, featureFlag, ct);
    }

    private static List<Identity.Domain.Entities.MenuItem> ApplyOverrides(
        List<Identity.Domain.Entities.MenuItem> items,
        Dictionary<Guid, Identity.Domain.Entities.TenantMenuOverride> overrides
    )
    {
        var result = new List<Identity.Domain.Entities.MenuItem>();
        foreach (var item in items)
        {
            if (!overrides.TryGetValue(item.Id, out var ov))
            {
                result.Add(item);
                continue;
            }
            if (ov.IsHidden)
                continue;

            // Clone the item before mutation â€” GetAllActiveAsync uses AsNoTracking() so
            // this is safe, but cloning makes the intent explicit and guards against
            // future repository changes that might re-enable tracking.
            var clone = item.ShallowClone();
            if (!string.IsNullOrEmpty(ov.NameEnOverride)) clone.NameEn = ov.NameEnOverride;
            if (!string.IsNullOrEmpty(ov.NameArOverride)) clone.NameAr = ov.NameArOverride;
            if (ov.OrderOverride.HasValue) clone.Order = ov.OrderOverride.Value;
            if (ov.ParentMenuItemIdOverride.HasValue)
            {
                clone.ParentMenuItemId =
                    ov.ParentMenuItemIdOverride.Value == Guid.Empty
                        ? null
                        : ov.ParentMenuItemIdOverride.Value;
            }
            result.Add(clone);
        }
        return result;
    }
}

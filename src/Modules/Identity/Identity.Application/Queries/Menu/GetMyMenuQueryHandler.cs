using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

public sealed class GetMyMenuQueryHandler : IQueryHandler<GetMyMenuQuery, MyMenuResponse>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IRoleMenuItemRepository _roleMenuItemRepository;
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureFlagService _featureFlagService;

    public GetMyMenuQueryHandler(
        IMenuItemRepository menuItemRepository,
        IRoleMenuItemRepository roleMenuItemRepository,
        ITenantMenuOverrideRepository overrideRepository,
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IFeatureFlagService featureFlagService
    )
    {
        _menuItemRepository = menuItemRepository;
        _roleMenuItemRepository = roleMenuItemRepository;
        _overrideRepository = overrideRepository;
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _featureFlagService = featureFlagService;
    }

    public async Task<Result<MyMenuResponse>> Handle(GetMyMenuQuery request, CancellationToken ct)
    {
        // 1. Get all active menu items
        var allMenuItems = await _menuItemRepository.GetAllActiveAsync(ct);

        // 2. Get admin's permissions as HashSet for fast lookup
        var adminPermissions = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var adminTenantId = _currentUser.TenantId;
        var isSuperAdmin = _currentUser.HasRole("super_admin");

        // 3. Get role-level menu visibility overrides
        //    Resolve admin's role GUIDs from DB (JWT stores role codes, not IDs)
        var roleIds = new List<Guid>();
        if (_currentUser.Id.HasValue)
        {
            var admin = await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
            if (admin != null)
            {
                roleIds = admin.AdminRoles.Select(ar => ar.RoleId).ToList();
            }
        }

        var roleMenuItems =
            roleIds.Count > 0 ? await _roleMenuItemRepository.GetByRoleIdsAsync(roleIds, ct) : [];

        // Build lookup sets for explicitly visible/hidden items across all admin's roles
        var explicitlyVisible = roleMenuItems
            .Where(rm => rm.IsVisible)
            .Select(rm => rm.MenuItemId)
            .ToHashSet();
        var explicitlyHidden = roleMenuItems
            .Where(rm => !rm.IsVisible)
            .Select(rm => rm.MenuItemId)
            .ToHashSet();
        // If any role explicitly shows it, the item is visible (most permissive wins)
        explicitlyHidden.ExceptWith(explicitlyVisible);

        // 4. Filter by permissions, tenant scope, and role visibility
        var visibleItems = allMenuItems
            .Where(m =>
                IsVisible(
                    m,
                    adminPermissions,
                    adminTenantId,
                    isSuperAdmin,
                    explicitlyVisible,
                    explicitlyHidden
                )
            )
            .ToList();

        // 5. Resolve tenant/user overrides
        var ancestorTenantIds = new List<Guid>();
        if (adminTenantId.HasValue)
        {
            var ancestors = await _tenantRepository.GetHierarchyAsync(adminTenantId.Value, ct);
            ancestorTenantIds = ancestors
                .Select(t => t.Id)
                .Where(id => id != adminTenantId.Value)
                .ToList();
        }

        var overrides = await _overrideRepository.GetResolvedOverridesAsync(
            _currentUser.Id,
            adminTenantId,
            ancestorTenantIds,
            ct
        );

        // Apply overrides: resolve per menu item (highest priority wins)
        var resolvedOverrides = ResolveOverrides(overrides);
        visibleItems = ApplyOverrides(visibleItems, resolvedOverrides);

        // 6. Build tree structure
        var tree = BuildTree(visibleItems, null, adminPermissions, isSuperAdmin);

        // 7. Prune empty parents (parents with no children and no href)
        var prunedTree = PruneEmptyParents(tree);

        // 8. Extract all routes
        var routes = ExtractRoutes(prunedTree);

        return new MyMenuResponse(prunedTree, routes);
    }

    private bool IsVisible(
        Identity.Domain.Entities.MenuItem item,
        HashSet<string> permissions,
        Guid? adminTenantId,
        bool isSuperAdmin,
        HashSet<Guid> explicitlyVisible,
        HashSet<Guid> explicitlyHidden
    )
    {
        // Super admin sees everything
        if (isSuperAdmin)
            return true;

        // Explicitly hidden by role override
        if (explicitlyHidden.Contains(item.Id))
            return false;

        // Explicitly visible by role override (skip permission check)
        if (explicitlyVisible.Contains(item.Id))
            return true;

        // Check feature flag (if set, feature must be enabled)
        if (!string.IsNullOrEmpty(item.FeatureFlag))
        {
            if (!_featureFlagService.IsEnabledForCurrentUser(item.FeatureFlag))
                return false;
        }

        // Check resource permission (if resource is set, admin needs {resource}.view)
        if (!string.IsNullOrEmpty(item.Resource))
        {
            var viewPermission = $"{item.Resource}.view";
            if (!permissions.Contains(viewPermission))
                return false;
        }

        // Check tenant scope
        if (!string.IsNullOrEmpty(item.TenantScopeJson))
        {
            try
            {
                var scopedTenants = JsonSerializer.Deserialize<List<Guid>>(item.TenantScopeJson);
                if (scopedTenants != null && scopedTenants.Count > 0)
                {
                    // If admin has no tenant, they can't see tenant-scoped items
                    if (!adminTenantId.HasValue)
                        return false;

                    // Check if admin's tenant is in the allowed list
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
                m.Id,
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

    /// <summary>
    /// Resolve overrides per menu item. Priority: User > Tenant > TenantAndChildren.
    /// Returns a dictionary keyed by MenuItemId with the winning override.
    /// </summary>
    private static Dictionary<Guid, Identity.Domain.Entities.TenantMenuOverride> ResolveOverrides(
        IReadOnlyList<Identity.Domain.Entities.TenantMenuOverride> overrides
    )
    {
        var result = new Dictionary<Guid, Identity.Domain.Entities.TenantMenuOverride>();

        // Group by menu item
        var grouped = overrides.GroupBy(o => o.MenuItemId);

        foreach (var group in grouped)
        {
            // Pick highest priority: User (0) < Tenant (1) < TenantAndChildren (2)
            // Lower enum value = higher priority
            var winner = group.OrderBy(o => o.Scope).First();
            result[group.Key] = winner;
        }

        return result;
    }

    /// <summary>
    /// Apply resolved overrides to menu items.
    /// Modifies NameEn, NameAr, Order, ParentMenuItemId and removes hidden items.
    /// </summary>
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

            // Skip hidden items
            if (ov.IsHidden)
                continue;

            // Apply field overrides (mutate in place, these are already in-memory copies)
            if (!string.IsNullOrEmpty(ov.NameEnOverride))
                item.NameEn = ov.NameEnOverride;
            if (!string.IsNullOrEmpty(ov.NameArOverride))
                item.NameAr = ov.NameArOverride;
            if (ov.OrderOverride.HasValue)
                item.Order = ov.OrderOverride.Value;
            if (ov.ParentMenuItemIdOverride.HasValue)
                item.ParentMenuItemId = ov.ParentMenuItemIdOverride.Value;

            result.Add(item);
        }

        return result;
    }
}

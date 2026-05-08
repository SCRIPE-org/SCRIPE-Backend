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
    private readonly IAdminRepository _adminRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureFlagService _featureFlagService;
    private readonly IIdEncryptionService _idEncryption;

    public GetMyMenuQueryHandler(
        IMenuItemRepository menuItemRepository,
        IRoleMenuItemRepository roleMenuItemRepository,
        ITenantMenuOverrideRepository overrideRepository,
        IAdminRepository adminRepository,
        IWorkspaceRepository workspaceRepository,
        ICurrentUser currentUser,
        IFeatureFlagService featureFlagService,
        IIdEncryptionService idEncryption
    )
    {
        _menuItemRepository = menuItemRepository;
        _roleMenuItemRepository = roleMenuItemRepository;
        _overrideRepository = overrideRepository;
        _adminRepository = adminRepository;
        _workspaceRepository = workspaceRepository;
        _currentUser = currentUser;
        _featureFlagService = featureFlagService;
        _idEncryption = idEncryption;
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
        var overrides = await _overrideRepository.GetResolvedOverridesAsync(
            _currentUser.Id,
            adminTenantId,
            ct
        );
        var resolvedOverrides = ResolveOverrides(overrides);
        visibleItems = ApplyOverrides(visibleItems, resolvedOverrides);

        // ── JIT Workspace path (no WorkspaceKey) ────────────────────────────────────
        // Returns ONLY the default (admin) workspace's menu tree plus lightweight
        // WorkspaceStub metadata for ALL workspaces.
        // Module workspace menus are NOT loaded here — they are fetched on demand
        // via GET /Menus/my?workspace={key} when the user navigates to that module.
        // ─────────────────────────────────────────────────────────────────────────────
        if (request.WorkspaceKey is null)
        {
            var workspaces = await _workspaceRepository.GetAllEnabledAsync(ct);

            // Sort deterministically so the "first" workspace is always the admin workspace
            var ordered = workspaces.OrderBy(w => w.SortOrder).ThenBy(w => w.Key).ToList();

            // The default workspace is the first Admin-type workspace; fall back to
            // index 0 if no Admin type is found (e.g. a fresh/minimal seed).
            var defaultWorkspace =
                ordered.FirstOrDefault(w => w.Type.ToString().Equals("Admin", StringComparison.OrdinalIgnoreCase))
                ?? ordered.FirstOrDefault();

            if (defaultWorkspace is null)
                return new MyMenuResponse([], [], [], []);

            // ── Build menu only for the default workspace ────────────────────────────
            var defaultWorkspaceItems = visibleItems
                .Where(m =>
                    m.WorkspaceId == defaultWorkspace.Id
                    || m.WorkspaceId is null          // legacy items with no workspace FK
                )
                .ToList();

            var defaultTree   = BuildTree(defaultWorkspaceItems, null, adminPermissions, isSuperAdmin);
            var defaultPruned = PruneEmptyParents(defaultTree);
            var defaultRoutes = ExtractRoutes(defaultPruned);

            // ── Build full menu groups for the DEFAULT workspace only ─────────────────
            var defaultGroup = new WorkspaceMenuGroup(
                WorkspaceId:      _idEncryption.Encrypt(defaultWorkspace.Id),
                WorkspaceKey:     defaultWorkspace.Key,
                WorkspaceNameEn:  defaultWorkspace.NameEn,
                WorkspaceNameAr:  defaultWorkspace.NameAr,
                WorkspaceIcon:    defaultWorkspace.Icon,
                WorkspaceSortOrder: defaultWorkspace.SortOrder,
                ColorHue:         defaultWorkspace.ColorHue,
                ColorChroma:      defaultWorkspace.ColorChroma,
                WorkspaceType:    defaultWorkspace.Type.ToString(),
                MenuItems:        defaultPruned,
                Routes:           defaultRoutes
            );

            // ── Build lightweight stubs for ALL workspaces (no menu items) ────────────
            var stubs = ordered
                .Select(w => new WorkspaceStub(
                    WorkspaceId:        _idEncryption.Encrypt(w.Id),
                    WorkspaceKey:       w.Key,
                    WorkspaceNameEn:    w.NameEn,
                    WorkspaceNameAr:    w.NameAr,
                    WorkspaceIcon:      w.Icon,
                    WorkspaceSortOrder: w.SortOrder,
                    ColorHue:           w.ColorHue,
                    ColorChroma:        w.ColorChroma,
                    WorkspaceType:      w.Type.ToString()
                ))
                .ToList();

            return new MyMenuResponse(
                defaultPruned,
                defaultRoutes,
                WorkspaceGroups: [defaultGroup],
                WorkspaceStubs:  stubs
            );
        }

        // ── Single-workspace path (WorkspaceKey provided → legacy flat sidebar) ──
        var targetWorkspace = await _workspaceRepository.GetByKeyAsync(request.WorkspaceKey, ct);
        if (targetWorkspace is not null)
        {
            visibleItems = visibleItems
                .Where(m => m.WorkspaceId == targetWorkspace.Id)
                .ToList();
        }

        var singleTree = BuildTree(visibleItems, null, adminPermissions, isSuperAdmin);
        var singlePruned = PruneEmptyParents(singleTree);
        var singleRoutes = ExtractRoutes(singlePruned);

        return new MyMenuResponse(singlePruned, singleRoutes);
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

        if (!string.IsNullOrEmpty(item.FeatureFlag))
        {
            if (!_featureFlagService.IsEnabledForCurrentUser(item.FeatureFlag))
                return false;
        }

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

            if (!string.IsNullOrEmpty(ov.NameEnOverride)) item.NameEn = ov.NameEnOverride;
            if (!string.IsNullOrEmpty(ov.NameArOverride)) item.NameAr = ov.NameArOverride;
            if (ov.OrderOverride.HasValue) item.Order = ov.OrderOverride.Value;
            if (ov.ParentMenuItemIdOverride.HasValue)
            {
                item.ParentMenuItemId =
                    ov.ParentMenuItemIdOverride.Value == Guid.Empty
                        ? null
                        : ov.ParentMenuItemIdOverride.Value;
            }
            result.Add(item);
        }
        return result;
    }
}

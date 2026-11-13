using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Handler for <see cref="GetAuthorizedRoutesQuery"/>.
///
/// Applies the SAME visibility rules as <see cref="GetAuthorizedNavigationQueryHandler"/>
/// but returns ONLY route strings — no icons, names, or tree structure.
/// This keeps the payload tiny (~2 KB) while giving the frontend a complete
/// route registry before any JIT workspace fetch happens.
/// </summary>
public sealed class GetAuthorizedRoutesQueryHandler
    : IRequestHandler<GetAuthorizedRoutesQuery, Result<AuthorizedRoutesResponse>>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IRoleMenuItemRepository _roleMenuItemRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public GetAuthorizedRoutesQueryHandler(
        IMenuItemRepository menuItemRepository,
        IRoleMenuItemRepository roleMenuItemRepository,
        IAdminRepository adminRepository,
        IWorkspaceRepository workspaceRepository,
        ITenantMenuOverrideRepository overrideRepository,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker
    )
    {
        _menuItemRepository = menuItemRepository;
        _roleMenuItemRepository = roleMenuItemRepository;
        _adminRepository = adminRepository;
        _workspaceRepository = workspaceRepository;
        _overrideRepository = overrideRepository;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<AuthorizedRoutesResponse>> Handle(
        GetAuthorizedRoutesQuery request,
        CancellationToken ct
    )
    {
        // 1. All active items
        var allMenuItems = await _menuItemRepository.GetAllActiveAsync(ct);

        var adminPermissions = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var adminTenantId = _currentUser.ContextTenantId ?? _currentUser.ClaimTenantId;
        var isSuperAdmin = _currentUser.IsSuperAdmin;

        // 2. Role-based visibility overrides
        var roleIds = new List<Guid>();
        if (_currentUser.Id.HasValue)
            roleIds = await _adminRepository.GetRoleIdsForAdminAsync(_currentUser.Id.Value, ct);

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

        var enabledFeatureFlags = await ResolveEnabledFeatureFlagsAsync(
            allMenuItems.Select(m => m.FeatureFlag),
            adminTenantId,
            isSuperAdmin,
            ct
        );

        // 3. Filter visible items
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

        // 4. Apply tenant/user overrides (hidden items removed)
        var overrides = await _overrideRepository.GetResolvedOverridesAsync(
            _currentUser.Id,
            adminTenantId,
            ct
        );
        visibleItems = ApplyHiddenOverrides(visibleItems, overrides);

        // 5. Get all workspaces (filter module workspaces for super-admins with no tenant)
        var workspaces = await _workspaceRepository.GetAllEnabledAsync(ct);
        var ordered = workspaces.OrderBy(w => w.SortOrder).ThenBy(w => w.Key).ToList();

        if (!adminTenantId.HasValue)
            ordered = ordered
                .Where(w => w.Type != Identity.Domain.Entities.WorkspaceType.Module)
                .ToList();

        // 6. Build workspace → routes map
        var workspaceRouteMap = new Dictionary<string, IReadOnlyList<string>>();
        var allRoutes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var ws in ordered)
        {
            var wsItems = visibleItems
                .Where(m => m.WorkspaceId == ws.Id || m.WorkspaceId is null)
                .ToList();

            var routes = ExtractRoutes(wsItems).Where(r => !string.IsNullOrWhiteSpace(r)).ToList();

            if (routes.Count > 0 || isSuperAdmin)
            {
                var homeRoute = adminTenantId.HasValue
                    ? ws.HomeRoute
                    : (ws.PlatformHomeRoute ?? ws.HomeRoute);
                if (
                    !string.IsNullOrWhiteSpace(homeRoute)
                    && !routes.Contains(homeRoute, StringComparer.OrdinalIgnoreCase)
                )
                {
                    routes.Insert(0, homeRoute);
                }

                if (
                    !string.IsNullOrWhiteSpace(ws.PlatformHomeRoute)
                    && !routes.Contains(ws.PlatformHomeRoute, StringComparer.OrdinalIgnoreCase)
                )
                {
                    routes.Add(ws.PlatformHomeRoute);
                }
            }

            workspaceRouteMap[ws.Key] = routes;
            foreach (var r in routes)
                allRoutes.Add(r);
        }

        return new AuthorizedRoutesResponse(
            Routes: allRoutes.Order().ToList(),
            WorkspaceRouteMap: workspaceRouteMap
        );
    }

    private async Task<HashSet<string>> ResolveEnabledFeatureFlagsAsync(
        IEnumerable<string?> featureFlags,
        Guid? tenantId,
        bool isSuperAdmin,
        CancellationToken ct
    )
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
        // Context gating applies to every admin, including SuperAdmin — a route that
        // only makes sense inside a tenant (or only at platform level) is never
        // in-context for someone who hasn't drilled into one, regardless of role.
        //   RequiresTenantContext  → item only makes sense inside a tenant (Catalog, Installed…)
        //   RequiresPlatformContext → item only makes sense at platform level (Definitions…)
        if (item.RequiresTenantContext && !adminTenantId.HasValue)
            return false;
        if (item.RequiresPlatformContext && adminTenantId.HasValue)
            return false;

        // SuperAdmin bypasses the remaining permission/visibility gates — they must be
        // able to reach every in-context route so the route guard (frontend allRoutes
        // check) never blocks them.
        if (isSuperAdmin)
            return true;

        if (explicitlyHidden.Contains(item.Id))
            return false;
        if (explicitlyVisible.Contains(item.Id))
            return true;

        if (
            !string.IsNullOrEmpty(item.FeatureFlag)
            && !enabledFeatureFlags.Contains(item.FeatureFlag)
        )
            return false;

        if (
            !string.IsNullOrEmpty(item.Resource)
            && !MenuPermissionEvaluator.HasResourceViewPermission(item.Resource, permissions)
        )
            return false;

        return true;
    }

    private static List<Identity.Domain.Entities.MenuItem> ApplyHiddenOverrides(
        List<Identity.Domain.Entities.MenuItem> items,
        IReadOnlyList<Identity.Domain.Entities.TenantMenuOverride> overrides
    )
    {
        var hiddenIds = overrides.Where(o => o.IsHidden).Select(o => o.MenuItemId).ToHashSet();
        return items.Where(m => !hiddenIds.Contains(m.Id)).ToList();
    }

    private static IEnumerable<string> ExtractRoutes(
        IEnumerable<Identity.Domain.Entities.MenuItem> items
    )
    {
        foreach (var item in items)
        {
            if (!string.IsNullOrEmpty(item.Href) && !item.Href.StartsWith('#'))
                yield return item.Href;
        }
    }
}

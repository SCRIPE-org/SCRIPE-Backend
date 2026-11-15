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
public sealed partial class GetAuthorizedRoutesQueryHandler
    : IRequestHandler<GetAuthorizedRoutesQuery, Result<AuthorizedRoutesResponse>>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IRoleMenuItemRepository _roleMenuItemRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAuthorizedRoutesQueryHandler"/>.
    /// </summary>
    /// <param name="menuItemRepository">Repository for retrieving menu items.</param>
    /// <param name="roleMenuItemRepository">Repository for resolving role-specific menu visibility.</param>
    /// <param name="adminRepository">Repository for retrieving administrator role assignments.</param>
    /// <param name="workspaceRepository">Repository for retrieving enabled workspaces.</param>
    /// <param name="overrideRepository">Repository for resolving tenant and user menu overrides.</param>
    /// <param name="currentUser">Accessor for the authenticated current principal.</param>
    /// <param name="featureChecker">Service for evaluating tenant feature flag enablement.</param>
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

    /// <summary>
    /// Handles <see cref="GetAuthorizedRoutesQuery"/> by computing all authorized route paths and workspace mappings.
    /// </summary>
    /// <param name="request">The query request instance.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the authorized routes and workspace route map.</returns>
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
}

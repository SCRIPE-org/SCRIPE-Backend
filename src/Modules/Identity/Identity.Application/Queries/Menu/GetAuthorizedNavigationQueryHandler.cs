using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Executes read operations to resolve the <see cref="GetAuthorizedNavigationQuery"/> query.
/// Queries the database using read-only optimization filters (AsNoTracking) to fetch specific detailed fields without tracking overhead.
/// </summary>
public sealed partial class GetAuthorizedNavigationQueryHandler
    : IRequestHandler<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>
{
    // Permissions that indicate the admin can manage subscriptions/upgrades.
    // Only admins with one of these see locked (unlicensed) workspaces.
    private static readonly HashSet<string> SubscriptionManagementPermissions = new(
        StringComparer.OrdinalIgnoreCase
    )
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

    /// <summary>
    /// Initializes a new instance of <see cref="GetAuthorizedNavigationQueryHandler"/>.
    /// </summary>
    /// <param name="menuItemRepository">Repository for retrieving menu items.</param>
    /// <param name="roleMenuItemRepository">Repository for resolving role-specific menu visibility.</param>
    /// <param name="overrideRepository">Repository for resolving tenant and user menu overrides.</param>
    /// <param name="adminRepository">Repository for retrieving administrator role assignments.</param>
    /// <param name="workspaceRepository">Repository for retrieving enabled workspaces.</param>
    /// <param name="currentUser">Accessor for the authenticated current principal.</param>
    /// <param name="featureChecker">Service for evaluating tenant feature flag enablement.</param>
    /// <param name="idEncryption">Service for encrypting internal entity identifiers.</param>
    /// <param name="pinRepository">Repository for retrieving workspace pins for the current administrator.</param>
    public GetAuthorizedNavigationQueryHandler(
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

    /// <summary>
    /// Handles <see cref="GetAuthorizedNavigationQuery"/> by building either the initial default workspace
    /// navigation payload or a JIT-loaded module workspace tree.
    /// </summary>
    /// <param name="request">The navigation query specifying an optional target workspace key.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the authorized menu tree, routes, and workspace groups.</returns>
    public async Task<Result<AuthorizedNavigationResponse>> Handle(
        GetAuthorizedNavigationQuery request,
        CancellationToken ct
    )
    {
        // 1. Get all active menu items
        var allMenuItems = await _menuItemRepository.GetAllActiveAsync(ct);

        // 2. Get admin's permissions as HashSet for fast lookup
        var adminPermissions = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var adminTenantId = _currentUser.ContextTenantId ?? _currentUser.ClaimTenantId;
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
            ct
        );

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

        // ── Fetch Pins ───────────────────────────────────────────────────────────
        IReadOnlyList<Identity.Domain.Entities.AdminWorkspacePin> pins =
            Array.Empty<Identity.Domain.Entities.AdminWorkspacePin>();
        if (_currentUser.Id is Guid pinAdminId)
            pins = await _pinRepository.GetByAdminIdAsync(pinAdminId, adminTenantId, ct);
        var pinDict = pins.ToDictionary(p => p.WorkspaceId, p => p.SortOrder);
        // ─────────────────────────────────────────────────────────────────────────────

        // ── JIT Workspace path (no WorkspaceKey) ────────────────────────────────────
        // Returns ONLY the default (admin) workspace's menu tree.
        // Module workspace menus are NOT loaded here — they are fetched on demand
        // via GET /Menus/navigation?workspace={key} when the user navigates to that module.
        // ─────────────────────────────────────────────────────────────────────────────
        if (request.WorkspaceKey is null)
        {
            return await BuildInitialWorkspaceNavigationAsync(
                visibleItems,
                adminPermissions,
                adminTenantId,
                isSuperAdmin,
                pinDict,
                ct
            );
        }

        return await BuildJitWorkspaceNavigationAsync(
            request.WorkspaceKey,
            visibleItems,
            adminPermissions,
            adminTenantId,
            isSuperAdmin,
            pinDict,
            ct
        );
    }
}

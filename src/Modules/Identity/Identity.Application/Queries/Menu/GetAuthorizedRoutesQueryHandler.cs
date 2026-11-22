using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Handles <see cref="GetAuthorizedRoutesQuery"/> via the shared <see cref="IMenuAccessEvaluator"/>.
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
    private readonly IAdminPermissionCache? _permissionCache;
    private readonly IMenuAccessEvaluator? _evaluator;
    private readonly ITenantMembershipRepository? _membershipRepository;
    private readonly IRoleRepository? _roleRepository;
    private readonly ITenantHierarchyService? _tenantHierarchyService;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAuthorizedRoutesQueryHandler"/>.
    /// </summary>
    public GetAuthorizedRoutesQueryHandler(
        IMenuItemRepository menuItemRepository,
        IRoleMenuItemRepository roleMenuItemRepository,
        IAdminRepository adminRepository,
        IWorkspaceRepository workspaceRepository,
        ITenantMenuOverrideRepository overrideRepository,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IAdminPermissionCache? permissionCache = null,
        IMenuAccessEvaluator? evaluator = null,
        ITenantMembershipRepository? membershipRepository = null,
        IRoleRepository? roleRepository = null,
        ITenantHierarchyService? tenantHierarchyService = null
    )
    {
        _menuItemRepository = menuItemRepository;
        _roleMenuItemRepository = roleMenuItemRepository;
        _adminRepository = adminRepository;
        _workspaceRepository = workspaceRepository;
        _overrideRepository = overrideRepository;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _permissionCache = permissionCache;
        _evaluator = evaluator;
        _membershipRepository = membershipRepository;
        _roleRepository = roleRepository;
        _tenantHierarchyService = tenantHierarchyService;
    }

    /// <summary>
    /// Returns deduplicated authorized routes, per-workspace route map, and route descriptors.
    /// </summary>
    public async Task<Result<AuthorizedRoutesResponse>> Handle(
        GetAuthorizedRoutesQuery request,
        CancellationToken ct
    )
    {
        var adminTenantId = _currentUser.ContextTenantId ?? _currentUser.ClaimTenantId;
        var evaluation = await MenuAccessEvaluationLoader.LoadAndEvaluateAsync(
            adminId: _currentUser.Id,
            effectiveTenantId: adminTenantId,
            claimTenantId: _currentUser.ClaimTenantId,
            isSuperAdmin: _currentUser.IsSuperAdmin,
            isSystemProtectedAdmin: _currentUser.IsSystemProtectedAdmin,
            permissions: _currentUser.Permissions,
            menuItemRepository: _menuItemRepository,
            workspaceRepository: _workspaceRepository,
            featureChecker: _featureChecker,
            roleMenuItemRepository: _roleMenuItemRepository,
            overrideRepository: _overrideRepository,
            adminRepository: _adminRepository,
            permissionCache: _permissionCache,
            evaluator: _evaluator,
            ct: ct,
            isMembershipContext: _currentUser.IsMembershipContext,
            membershipRepository: _membershipRepository,
            roleRepository: _roleRepository,
            tenantHierarchyService: _tenantHierarchyService
        );

        return new AuthorizedRoutesResponse(
            evaluation.AuthorizedRoutes,
            evaluation.WorkspaceRouteMap,
            evaluation.RouteDescriptors
        );
    }
}

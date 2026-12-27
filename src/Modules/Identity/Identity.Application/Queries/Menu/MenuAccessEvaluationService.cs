using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Evaluates live workspace and menu access for the current user in the active request context.
/// </summary>
public sealed class MenuAccessEvaluationService : IMenuAccessEvaluationService
{
    private readonly ICurrentUser _currentUser;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IFeatureChecker _featureChecker;
    private readonly IRoleMenuItemRepository? _roleMenuItemRepository;
    private readonly IUserRepository? _userRepository;
    private readonly IUserPermissionCache? _permissionCache;
    private readonly IMenuAccessEvaluator? _evaluator;
    private readonly ITenantMembershipRepository? _membershipRepository;
    private readonly IRoleRepository? _roleRepository;
    private readonly ITenantHierarchyService? _tenantHierarchyService;
    private readonly IRoleWorkspaceEntryPolicyRepository? _roleWorkspaceEntryPolicyRepository;
    private readonly IUserWorkspaceEntryPreferenceRepository? _userWorkspaceEntryPreferenceRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="MenuAccessEvaluationService"/>.
    /// </summary>
    public MenuAccessEvaluationService(
        ICurrentUser currentUser,
        IMenuItemRepository menuItemRepository,
        IWorkspaceRepository workspaceRepository,
        IFeatureChecker featureChecker,
        IRoleMenuItemRepository? roleMenuItemRepository = null,
        IUserRepository? userRepository = null,
        IUserPermissionCache? permissionCache = null,
        IMenuAccessEvaluator? evaluator = null,
        ITenantMembershipRepository? membershipRepository = null,
        IRoleRepository? roleRepository = null,
        ITenantHierarchyService? tenantHierarchyService = null,
        IRoleWorkspaceEntryPolicyRepository? roleWorkspaceEntryPolicyRepository = null,
        IUserWorkspaceEntryPreferenceRepository? userWorkspaceEntryPreferenceRepository = null
    )
    {
        _currentUser = currentUser;
        _menuItemRepository = menuItemRepository;
        _workspaceRepository = workspaceRepository;
        _featureChecker = featureChecker;
        _roleMenuItemRepository = roleMenuItemRepository;
        _userRepository = userRepository;
        _permissionCache = permissionCache;
        _evaluator = evaluator;
        _membershipRepository = membershipRepository;
        _roleRepository = roleRepository;
        _tenantHierarchyService = tenantHierarchyService;
        _roleWorkspaceEntryPolicyRepository = roleWorkspaceEntryPolicyRepository;
        _userWorkspaceEntryPreferenceRepository = userWorkspaceEntryPreferenceRepository;
    }

    /// <inheritdoc />
    public Task<MenuAccessEvaluationResult> EvaluateForCurrentUserAsync(
        CancellationToken ct = default
    )
    {
        var effectiveTenantId =
            _currentUser.ContextTenantId ?? _currentUser.ClaimTenantId ?? _currentUser.TenantId;

        return MenuAccessEvaluationLoader.LoadAndEvaluateAsync(
            userId: _currentUser.Id,
            effectiveTenantId: effectiveTenantId,
            claimTenantId: _currentUser.ClaimTenantId,
            isSuperUser: _currentUser.IsSuperUser,
            isSystemProtectedUser: _currentUser.IsSystemProtectedUser,
            permissions: _currentUser.Permissions,
            menuItemRepository: _menuItemRepository,
            workspaceRepository: _workspaceRepository,
            featureChecker: _featureChecker,
            roleMenuItemRepository: _roleMenuItemRepository,
            userRepository: _userRepository,
            permissionCache: _permissionCache,
            evaluator: _evaluator,
            ct: ct,
            isMembershipContext: _currentUser.IsMembershipContext,
            membershipRepository: _membershipRepository,
            roleRepository: _roleRepository,
            includeScopedRoles: true,
            tenantHierarchyService: _tenantHierarchyService,
            roleWorkspaceEntryPolicyRepository: _roleWorkspaceEntryPolicyRepository,
            userWorkspaceEntryPreferenceRepository: _userWorkspaceEntryPreferenceRepository
        );
    }
}

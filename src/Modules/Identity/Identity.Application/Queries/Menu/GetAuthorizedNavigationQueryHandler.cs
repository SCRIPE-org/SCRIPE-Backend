using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Handles <see cref="GetAuthorizedNavigationQuery"/> via the shared <see cref="IMenuAccessEvaluator"/>
/// and <see cref="UserLandingResolutionService"/>.
/// </summary>
public sealed partial class GetAuthorizedNavigationQueryHandler
    : IRequestHandler<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IRoleMenuItemRepository _roleMenuItemRepository;
    private readonly IUserRepository _userRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUserWorkspacePinRepository _pinRepository;
    private readonly IUserPermissionCache? _permissionCache;
    private readonly IMenuAccessEvaluator? _evaluator;
    private readonly UserLandingResolutionService? _landingResolutionService;
    private readonly ISovereignAccountRepository? _sovereignRepository;
    private readonly ITenantMembershipRepository? _membershipRepository;
    private readonly IRoleRepository? _roleRepository;
    private readonly ITenantHierarchyService? _tenantHierarchyService;
    private readonly ISubscriptionStatusProvider? _subscriptionStatusProvider;
    private readonly IRoleWorkspaceEntryPolicyRepository? _roleWorkspaceEntryPolicyRepository;
    private readonly IUserWorkspaceEntryPreferenceRepository? _userWorkspaceEntryPreferenceRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAuthorizedNavigationQueryHandler"/>.
    /// </summary>
    public GetAuthorizedNavigationQueryHandler(
        IMenuItemRepository menuItemRepository,
        IRoleMenuItemRepository roleMenuItemRepository,
        IUserRepository userRepository,
        IWorkspaceRepository workspaceRepository,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IIdEncryptionService idEncryption,
        IUserWorkspacePinRepository pinRepository,
        IUserPermissionCache? permissionCache = null,
        IMenuAccessEvaluator? evaluator = null,
        UserLandingResolutionService? landingResolutionService = null,
        ISovereignAccountRepository? sovereignRepository = null,
        ITenantMembershipRepository? membershipRepository = null,
        IRoleRepository? roleRepository = null,
        ITenantHierarchyService? tenantHierarchyService = null,
        ISubscriptionStatusProvider? subscriptionStatusProvider = null,
        IRoleWorkspaceEntryPolicyRepository? roleWorkspaceEntryPolicyRepository = null,
        IUserWorkspaceEntryPreferenceRepository? userWorkspaceEntryPreferenceRepository = null
    )
    {
        _menuItemRepository = menuItemRepository;
        _roleMenuItemRepository = roleMenuItemRepository;
        _userRepository = userRepository;
        _workspaceRepository = workspaceRepository;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _idEncryption = idEncryption;
        _pinRepository = pinRepository;
        _permissionCache = permissionCache;
        _evaluator = evaluator;
        _landingResolutionService = landingResolutionService;
        _sovereignRepository = sovereignRepository;
        _membershipRepository = membershipRepository;
        _roleRepository = roleRepository;
        _tenantHierarchyService = tenantHierarchyService;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _roleWorkspaceEntryPolicyRepository = roleWorkspaceEntryPolicyRepository;
        _userWorkspaceEntryPreferenceRepository = userWorkspaceEntryPreferenceRepository;
    }

    /// <summary>
    /// Builds authorized sidebar navigation groups, trees, routes, and resolved landing metadata.
    /// </summary>
    public async Task<Result<AuthorizedNavigationResponse>> Handle(
        GetAuthorizedNavigationQuery request,
        CancellationToken ct
    )
    {
        var userTenantId = _currentUser.ContextTenantId ?? _currentUser.ClaimTenantId;
        var userPermissions = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bypassesPbac = _currentUser.IsSuperUser || _currentUser.IsSystemProtectedUser;

        var evaluation = await MenuAccessEvaluationLoader.LoadAndEvaluateAsync(
            userId: _currentUser.Id,
            effectiveTenantId: userTenantId,
            claimTenantId: _currentUser.ClaimTenantId,
            isSuperUser: _currentUser.IsSuperUser,
            isSystemProtectedUser: _currentUser.IsSystemProtectedUser,
            permissions: userPermissions,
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
            tenantHierarchyService: _tenantHierarchyService,
            includeScopedRoles: string.IsNullOrWhiteSpace(request.WorkspaceKey),
            roleWorkspaceEntryPolicyRepository: _roleWorkspaceEntryPolicyRepository,
            userWorkspaceEntryPreferenceRepository: _userWorkspaceEntryPreferenceRepository
        );

        var pinDict = await DefaultPinnedWorkspaceSelector.ResolvePinsAsync(
            _currentUser.Id,
            userTenantId,
            _pinRepository,
            ct
        );

        var resolver =
            _landingResolutionService
            ?? new UserLandingResolutionService(NullLogger<UserLandingResolutionService>.Instance);
        var isSuperUserImmune = UserLandingResolutionService.ComputeIsSuperUserImmune(
            evaluation,
            userTenantId,
            _currentUser.ClaimTenantId,
            _currentUser.IsSuperUser,
            _currentUser.IsSystemProtectedUser,
            _currentUser.IsMembershipContext
        );

        if (!string.IsNullOrWhiteSpace(request.WorkspaceKey))
        {
            return BuildJitWorkspaceResponse(
                evaluation,
                request.WorkspaceKey,
                pinDict,
                userPermissions,
                bypassesPbac,
                userTenantId,
                isSuperUserImmune,
                resolver
            );
        }

        var preference =
            _currentUser.Id is Guid prefUserId && _sovereignRepository is not null
                ? await _sovereignRepository.GetPreferenceReadOnlyAsync(prefUserId, ct)
                : null;

        var mustChangePassword =
            string.Equals(_currentUser.GetClaim("mcp"), "true", StringComparison.OrdinalIgnoreCase)
            || evaluation.LoadedUser?.MustChangePassword == true;

        string? subscriptionStatus = null;
        if (
            userTenantId.HasValue
            && (_currentUser.IsMembershipContext || !bypassesPbac)
            && _subscriptionStatusProvider is not null
        )
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                userTenantId.Value,
                ct
            );
            subscriptionStatus = subInfo?.Status;
        }

        var landing = await resolver.ResolveAsync(
            evaluation,
            preference,
            _currentUser,
            userTenantId,
            includeCandidateTrace: false,
            redirectPath: request.Redirect,
            mustChangePassword: mustChangePassword,
            subscriptionStatus: subscriptionStatus
        );

        return BuildBootstrapResponse(
            evaluation,
            pinDict,
            userPermissions,
            bypassesPbac,
            userTenantId,
            isSuperUserImmune,
            resolver,
            landing
        );
    }
}

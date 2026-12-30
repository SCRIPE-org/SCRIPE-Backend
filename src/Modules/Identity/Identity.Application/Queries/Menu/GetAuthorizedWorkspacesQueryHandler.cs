using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Handles <see cref="GetAuthorizedWorkspacesQuery"/> via the shared <see cref="IMenuAccessEvaluator"/>.
/// </summary>
public sealed class GetAuthorizedWorkspacesQueryHandler
    : IRequestHandler<GetAuthorizedWorkspacesQuery, Result<IReadOnlyList<WorkspaceStub>>>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUserWorkspacePinRepository _pinRepository;
    private readonly IRoleMenuItemRepository? _roleMenuItemRepository;
    private readonly IUserRepository? _userRepository;
    private readonly IUserPermissionCache? _permissionCache;
    private readonly IMenuAccessEvaluator? _evaluator;
    private readonly ITenantMembershipRepository? _membershipRepository;
    private readonly IRoleRepository? _roleRepository;
    private readonly ITenantHierarchyService? _tenantHierarchyService;
    private readonly IRoleWorkspaceEntryPolicyRepository? _roleWorkspaceEntryPolicyRepository;
    private readonly IUserWorkspaceEntryPreferenceRepository? _userWorkspaceEntryPreferenceRepository;
    private readonly UserLandingResolutionService? _landingResolutionService;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAuthorizedWorkspacesQueryHandler"/>.
    /// </summary>
    public GetAuthorizedWorkspacesQueryHandler(
        IWorkspaceRepository workspaceRepository,
        IMenuItemRepository menuItemRepository,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IIdEncryptionService idEncryption,
        IUserWorkspacePinRepository pinRepository,
        IRoleMenuItemRepository? roleMenuItemRepository = null,
        IUserRepository? userRepository = null,
        IUserPermissionCache? permissionCache = null,
        IMenuAccessEvaluator? evaluator = null,
        ITenantMembershipRepository? membershipRepository = null,
        IRoleRepository? roleRepository = null,
        ITenantHierarchyService? tenantHierarchyService = null,
        IRoleWorkspaceEntryPolicyRepository? roleWorkspaceEntryPolicyRepository = null,
        IUserWorkspaceEntryPreferenceRepository? userWorkspaceEntryPreferenceRepository = null,
        UserLandingResolutionService? landingResolutionService = null
    )
    {
        _workspaceRepository = workspaceRepository;
        _menuItemRepository = menuItemRepository;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _idEncryption = idEncryption;
        _pinRepository = pinRepository;
        _roleMenuItemRepository = roleMenuItemRepository;
        _userRepository = userRepository;
        _permissionCache = permissionCache;
        _evaluator = evaluator;
        _membershipRepository = membershipRepository;
        _roleRepository = roleRepository;
        _tenantHierarchyService = tenantHierarchyService;
        _roleWorkspaceEntryPolicyRepository = roleWorkspaceEntryPolicyRepository;
        _userWorkspaceEntryPreferenceRepository = userWorkspaceEntryPreferenceRepository;
        _landingResolutionService = landingResolutionService;
    }

    /// <summary>
    /// Returns authorized workspaces for the current user and context.
    /// </summary>
    public async Task<Result<IReadOnlyList<WorkspaceStub>>> Handle(
        GetAuthorizedWorkspacesQuery request,
        CancellationToken ct
    )
    {
        var userTenantId = _currentUser.ContextTenantId ?? _currentUser.ClaimTenantId;
        var evaluation = await MenuAccessEvaluationLoader.LoadAndEvaluateAsync(
            userId: _currentUser.Id,
            effectiveTenantId: userTenantId,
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

        // Read only explicit persisted active pins without injecting a synthetic default pin.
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

        var hasTenantContext = userTenantId.HasValue;
        var stubs = evaluation
            .Workspaces.Where(w => w.IsIncludedInRail)
            .Select(w =>
            {
                var ws = w.Workspace;
                var isPinned = pinDict.ContainsKey(ws.Id);
                var entry = resolver.ResolveWorkspaceEntry(
                    w,
                    evaluation,
                    hasTenantContext,
                    isSuperUserImmune,
                    includeCandidateTrace: false,
                    userId: _currentUser.Id,
                    effectiveTenantId: userTenantId,
                    isImpersonating: _currentUser.IsImpersonating,
                    recordTelemetry: true
                );
                return new WorkspaceStub(
                    WorkspaceId: _idEncryption.Encrypt(ws.Id),
                    WorkspaceKey: ws.Key,
                    WorkspaceNameEn: ws.NameEn,
                    WorkspaceNameAr: ws.NameAr,
                    WorkspaceIcon: ws.Icon,
                    WorkspaceSortOrder: ws.SortOrder,
                    ColorHue: ws.ColorHue,
                    ColorChroma: ws.ColorChroma,
                    WorkspaceType: ws.Type.ToString(),
                    IsLocked: w.IsLocked,
                    ContextScope: ws.ContextScope.ToString(),
                    HomeRoute: ws.HomeRoute,
                    PlatformHomeRoute: w.EffectivePlatformHomeRoute,
                    IsPinned: isPinned,
                    PinSortOrder: isPinned ? pinDict[ws.Id] : null,
                    AccessibleItemCount: w.AccessibleVisibleItemCount,
                    LockReason: w.LockReason ?? "None",
                    EffectiveHomeRoute: entry.EffectiveHomeRoute,
                    EffectiveHomeSource: entry.EffectiveHomeSource,
                    EffectiveHomeMenuSlug: entry.EffectiveHomeMenuSlug,
                    EffectiveHomeLabelEn: entry.EffectiveHomeLabelEn,
                    EffectiveHomeLabelAr: entry.EffectiveHomeLabelAr,
                    IsEffectiveHomeEnforced: entry.IsEnforced,
                    EnforcingRoleName: entry.EnforcingRoleName
                );
            })
            .ToList();

        return stubs;
    }
}

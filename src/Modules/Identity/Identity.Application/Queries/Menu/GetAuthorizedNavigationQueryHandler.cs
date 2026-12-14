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
/// and <see cref="AdminLandingResolutionService"/>.
/// </summary>
public sealed partial class GetAuthorizedNavigationQueryHandler
    : IRequestHandler<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IRoleMenuItemRepository _roleMenuItemRepository;
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminWorkspacePinRepository _pinRepository;
    private readonly IAdminPermissionCache? _permissionCache;
    private readonly IMenuAccessEvaluator? _evaluator;
    private readonly AdminLandingResolutionService? _landingResolutionService;
    private readonly ISovereignAccountRepository? _sovereignRepository;
    private readonly ITenantMembershipRepository? _membershipRepository;
    private readonly IRoleRepository? _roleRepository;
    private readonly ITenantHierarchyService? _tenantHierarchyService;
    private readonly ISubscriptionStatusProvider? _subscriptionStatusProvider;
    private readonly IRoleWorkspaceEntryPolicyRepository? _roleWorkspaceEntryPolicyRepository;
    private readonly IAdminWorkspaceEntryPreferenceRepository? _adminWorkspaceEntryPreferenceRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAuthorizedNavigationQueryHandler"/>.
    /// </summary>
    public GetAuthorizedNavigationQueryHandler(
        IMenuItemRepository menuItemRepository,
        IRoleMenuItemRepository roleMenuItemRepository,
        ITenantMenuOverrideRepository overrideRepository,
        IAdminRepository adminRepository,
        IWorkspaceRepository workspaceRepository,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IIdEncryptionService idEncryption,
        IAdminWorkspacePinRepository pinRepository,
        IAdminPermissionCache? permissionCache = null,
        IMenuAccessEvaluator? evaluator = null,
        AdminLandingResolutionService? landingResolutionService = null,
        ISovereignAccountRepository? sovereignRepository = null,
        ITenantMembershipRepository? membershipRepository = null,
        IRoleRepository? roleRepository = null,
        ITenantHierarchyService? tenantHierarchyService = null,
        ISubscriptionStatusProvider? subscriptionStatusProvider = null,
        IRoleWorkspaceEntryPolicyRepository? roleWorkspaceEntryPolicyRepository = null,
        IAdminWorkspaceEntryPreferenceRepository? adminWorkspaceEntryPreferenceRepository = null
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
        _permissionCache = permissionCache;
        _evaluator = evaluator;
        _landingResolutionService = landingResolutionService;
        _sovereignRepository = sovereignRepository;
        _membershipRepository = membershipRepository;
        _roleRepository = roleRepository;
        _tenantHierarchyService = tenantHierarchyService;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _roleWorkspaceEntryPolicyRepository = roleWorkspaceEntryPolicyRepository;
        _adminWorkspaceEntryPreferenceRepository = adminWorkspaceEntryPreferenceRepository;
    }

    /// <summary>
    /// Builds authorized sidebar navigation groups, trees, routes, and resolved landing metadata.
    /// </summary>
    public async Task<Result<AuthorizedNavigationResponse>> Handle(
        GetAuthorizedNavigationQuery request,
        CancellationToken ct
    )
    {
        var adminTenantId = _currentUser.ContextTenantId ?? _currentUser.ClaimTenantId;
        var adminPermissions = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bypassesPbac = _currentUser.IsSuperAdmin || _currentUser.IsSystemProtectedAdmin;

        var evaluation = await MenuAccessEvaluationLoader.LoadAndEvaluateAsync(
            adminId: _currentUser.Id,
            effectiveTenantId: adminTenantId,
            claimTenantId: _currentUser.ClaimTenantId,
            isSuperAdmin: _currentUser.IsSuperAdmin,
            isSystemProtectedAdmin: _currentUser.IsSystemProtectedAdmin,
            permissions: adminPermissions,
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
            tenantHierarchyService: _tenantHierarchyService,
            includeScopedRoles: string.IsNullOrWhiteSpace(request.WorkspaceKey),
            roleWorkspaceEntryPolicyRepository: _roleWorkspaceEntryPolicyRepository,
            adminWorkspaceEntryPreferenceRepository: _adminWorkspaceEntryPreferenceRepository
        );

        var pins = (
            _currentUser.Id is Guid pinAdminId
                ? await _pinRepository.GetByAdminIdAsync(pinAdminId, adminTenantId, ct)
                : null
        ) ?? [];
        var pinDict = pins.ToDictionary(p => p.WorkspaceId, p => p.SortOrder);
        await DefaultPinnedWorkspaceSelector.ProjectVirtualDefaultPinIfFreshAsync(
            evaluation,
            pinDict,
            _currentUser.Id,
            adminTenantId,
            _currentUser.IsImpersonating,
            _pinRepository,
            ct
        );

        var resolver = _landingResolutionService
            ?? new AdminLandingResolutionService(
                NullLogger<AdminLandingResolutionService>.Instance
            );
        var isSuperAdminImmune = AdminLandingResolutionService.ComputeIsSuperAdminImmune(
            evaluation,
            adminTenantId,
            _currentUser.ClaimTenantId,
            _currentUser.IsSuperAdmin,
            _currentUser.IsSystemProtectedAdmin,
            _currentUser.IsMembershipContext
        );

        if (!string.IsNullOrWhiteSpace(request.WorkspaceKey))
        {
            return BuildJitWorkspaceResponse(
                evaluation,
                request.WorkspaceKey,
                pinDict,
                adminPermissions,
                bypassesPbac,
                adminTenantId,
                isSuperAdminImmune,
                resolver
            );
        }

        var preference =
            _currentUser.Id is Guid prefAdminId && _sovereignRepository is not null
                ? await _sovereignRepository.GetPreferenceReadOnlyAsync(prefAdminId, ct)
                : null;

        var mustChangePassword =
            string.Equals(_currentUser.GetClaim("mcp"), "true", StringComparison.OrdinalIgnoreCase)
            || evaluation.LoadedAdmin?.MustChangePassword == true;

        string? subscriptionStatus = null;
        if (
            adminTenantId.HasValue
            && (_currentUser.IsMembershipContext || !bypassesPbac)
            && _subscriptionStatusProvider is not null
        )
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                adminTenantId.Value,
                ct
            );
            subscriptionStatus = subInfo?.Status;
        }

        var landing = await resolver.ResolveAsync(
            evaluation,
            preference,
            _currentUser,
            adminTenantId,
            includeCandidateTrace: false,
            redirectPath: request.Redirect,
            mustChangePassword: mustChangePassword,
            subscriptionStatus: subscriptionStatus
        );

        return BuildBootstrapResponse(
            evaluation,
            pinDict,
            adminPermissions,
            bypassesPbac,
            adminTenantId,
            isSuperAdminImmune,
            resolver,
            landing
        );
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.User;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Identity.Application.Queries.User;

/// <summary>
/// Evaluates and explains the effective 6-tier landing decision for a target operator without mutating state.
/// </summary>
public sealed partial class GetUserEffectiveLandingQueryHandler
    : IRequestHandler<GetUserEffectiveLandingQuery, Result<EffectiveLandingDiagnosticResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IUserSecurityService _userSecurityService;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IRoleMenuItemRepository _roleMenuItemRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IFeatureChecker _featureChecker;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ILocalizer _l;
    private readonly UserLandingResolutionService? _landingResolutionService;
    private readonly IUserPermissionCache? _permissionCache;
    private readonly IMenuAccessEvaluator? _evaluator;
    private readonly ITenantMembershipRepository? _membershipRepository;
    private readonly IRoleRepository? _roleRepository;
    private readonly ITenantHierarchyService? _tenantHierarchyService;
    private readonly ITenantMembershipContextResolver? _membershipContextResolver;
    private readonly ISubscriptionStatusProvider? _subscriptionStatusProvider;
    private readonly IRoleWorkspaceEntryPolicyRepository? _roleWorkspaceEntryPolicyRepository;
    private readonly IUserWorkspaceEntryPreferenceRepository? _userWorkspaceEntryPreferenceRepository;
    private readonly IWorkspaceEntryDiagnosticsService? _workspaceEntryDiagnosticsService;

    /// <summary>
    /// Initializes a new instance of <see cref="GetUserEffectiveLandingQueryHandler"/>.
    /// </summary>
    public GetUserEffectiveLandingQueryHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IUserSecurityService userSecurityService,
        IMenuItemRepository menuItemRepository,
        IRoleMenuItemRepository roleMenuItemRepository,
        IWorkspaceRepository workspaceRepository,
        IFeatureChecker featureChecker,
        ISovereignAccountRepository sovereignRepository,
        ILocalizer localizer,
        UserLandingResolutionService? landingResolutionService = null,
        IUserPermissionCache? permissionCache = null,
        IMenuAccessEvaluator? evaluator = null,
        ITenantMembershipRepository? membershipRepository = null,
        IRoleRepository? roleRepository = null,
        ITenantHierarchyService? tenantHierarchyService = null,
        ITenantMembershipContextResolver? membershipContextResolver = null,
        ISubscriptionStatusProvider? subscriptionStatusProvider = null,
        IRoleWorkspaceEntryPolicyRepository? roleWorkspaceEntryPolicyRepository = null,
        IUserWorkspaceEntryPreferenceRepository? userWorkspaceEntryPreferenceRepository = null,
        IWorkspaceEntryDiagnosticsService? workspaceEntryDiagnosticsService = null
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _userSecurityService = userSecurityService;
        _menuItemRepository = menuItemRepository;
        _roleMenuItemRepository = roleMenuItemRepository;
        _workspaceRepository = workspaceRepository;
        _featureChecker = featureChecker;
        _sovereignRepository = sovereignRepository;
        _l = localizer;
        _landingResolutionService = landingResolutionService;
        _permissionCache = permissionCache;
        _evaluator = evaluator;
        _membershipRepository = membershipRepository;
        _roleRepository = roleRepository;
        _tenantHierarchyService = tenantHierarchyService;
        _membershipContextResolver = membershipContextResolver;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _roleWorkspaceEntryPolicyRepository = roleWorkspaceEntryPolicyRepository;
        _userWorkspaceEntryPreferenceRepository = userWorkspaceEntryPreferenceRepository;
        _workspaceEntryDiagnosticsService = workspaceEntryDiagnosticsService;
    }

    /// <inheritdoc />
    public async Task<Result<EffectiveLandingDiagnosticResponse>> Handle(
        GetUserEffectiveLandingQuery request,
        CancellationToken ct
    )
    {
        var userId = _idEncryption.TryDecrypt(request.UserId);
        if (userId is null || userId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }

        var user = await _userRepository.GetWithRolesAsync(userId.Value, ct);
        if (user is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var tenantResolution = await ResolveEffectiveTenantForCallerAsync(user, request, ct);
        if (tenantResolution.IsFailure)
            return tenantResolution.Error!;

        var (effectiveTenantId, accessibleTenantIds) = tenantResolution.Value;
        var tokenData = _userSecurityService.ExtractTokenData(user);
        var targetContext = await ResolveTargetContextAsync(
            user,
            effectiveTenantId,
            tokenData,
            ct
        );

        var evaluation = await MenuAccessEvaluationLoader.LoadAndEvaluateAsync(
            userId: user.Id,
            effectiveTenantId: effectiveTenantId,
            claimTenantId: user.TenantId,
            isSuperUser: targetContext.IsSuperUser,
            isSystemProtectedUser: targetContext.IsSystemProtectedUser,
            permissions: targetContext.Permissions,
            menuItemRepository: _menuItemRepository,
            workspaceRepository: _workspaceRepository,
            featureChecker: _featureChecker,
            roleMenuItemRepository: _roleMenuItemRepository,
            userRepository: _userRepository,
            permissionCache: _permissionCache,
            evaluator: _evaluator,
            ct: ct,
            isMembershipContext: targetContext.IsMembershipContext,
            membershipRepository: _membershipRepository,
            roleRepository: _roleRepository,
            includeScopedRoles: true,
            tenantHierarchyService: _tenantHierarchyService,
            roleWorkspaceEntryPolicyRepository: _roleWorkspaceEntryPolicyRepository,
            userWorkspaceEntryPreferenceRepository: _userWorkspaceEntryPreferenceRepository
        );

        string? subscriptionStatus = null;
        if (
            effectiveTenantId.HasValue
            && !targetContext.IsSuperUser
            && !targetContext.IsSystemProtectedUser
            && _subscriptionStatusProvider is not null
        )
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                effectiveTenantId.Value,
                ct
            );
            subscriptionStatus = subInfo?.Status;
        }

        var pref = await _sovereignRepository.GetPreferenceReadOnlyAsync(user.Id, ct);
        var resolver =
            _landingResolutionService
            ?? new UserLandingResolutionService(NullLogger<UserLandingResolutionService>.Instance);

        var outcome = resolver.ResolveWithTrace(
            evaluation: evaluation,
            preference: pref,
            effectiveTenantId: effectiveTenantId,
            claimTenantId: user.TenantId,
            isSuperUser: targetContext.IsSuperUser,
            isSystemProtectedUser: targetContext.IsSystemProtectedUser,
            isMembershipContext: targetContext.IsMembershipContext,
            includeCandidateTrace: true,
            mustChangePassword: user.MustChangePassword,
            subscriptionStatus: subscriptionStatus
        );

        var (scopedLanding, scopedRoleCandidates) = FilterDiagnosticsForCallerScope(
            outcome.Landing,
            outcome.RoleCandidates,
            evaluation.ScopedRoles,
            accessibleTenantIds
        );

        var diagnosticsService =
            _workspaceEntryDiagnosticsService ?? new WorkspaceEntryDiagnosticsService();
        var workspaceEntries = diagnosticsService.BuildDiagnostics(
            evaluation,
            effectiveTenantId,
            isSuperUserImmune: outcome.IsPlatformSuperUser || outcome.IsTenantSuperUser,
            workspaceKeyFilter: request.WorkspaceKey,
            accessibleTenantIds: accessibleTenantIds
        );

        var contextKey = effectiveTenantId?.ToString("D") ?? "platform";
        return new EffectiveLandingDiagnosticResponse(
            UserId: request.UserId,
            EffectiveTenantId: effectiveTenantId.HasValue
                ? _idEncryption.Encrypt(effectiveTenantId.Value)
                : null,
            ActiveContextKey: contextKey,
            IsPlatformSuperUser: outcome.IsPlatformSuperUser,
            IsTenantSuperUser: outcome.IsTenantSuperUser,
            IsMembershipContext: targetContext.IsMembershipContext,
            ActivePreferenceTarget: outcome.ActivePreferenceTarget,
            Landing: scopedLanding,
            RoleCandidates: scopedRoleCandidates,
            WorkspaceEntries: workspaceEntries
        );
    }
}

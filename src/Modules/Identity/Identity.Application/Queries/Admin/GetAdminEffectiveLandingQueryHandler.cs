using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Evaluates and explains the effective 6-tier landing decision for a target administrator without mutating state.
/// </summary>
public sealed partial class GetAdminEffectiveLandingQueryHandler
    : IRequestHandler<GetAdminEffectiveLandingQuery, Result<EffectiveLandingDiagnosticResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAdminSecurityService _adminSecurityService;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IRoleMenuItemRepository _roleMenuItemRepository;
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IFeatureChecker _featureChecker;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ILocalizer _l;
    private readonly AdminLandingResolutionService? _landingResolutionService;
    private readonly IAdminPermissionCache? _permissionCache;
    private readonly IMenuAccessEvaluator? _evaluator;
    private readonly ITenantMembershipRepository? _membershipRepository;
    private readonly IRoleRepository? _roleRepository;
    private readonly ITenantHierarchyService? _tenantHierarchyService;
    private readonly ITenantMembershipContextResolver? _membershipContextResolver;
    private readonly ISubscriptionStatusProvider? _subscriptionStatusProvider;
    private readonly IRoleWorkspaceEntryPolicyRepository? _roleWorkspaceEntryPolicyRepository;
    private readonly IAdminWorkspaceEntryPreferenceRepository? _adminWorkspaceEntryPreferenceRepository;
    private readonly IWorkspaceEntryDiagnosticsService? _workspaceEntryDiagnosticsService;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAdminEffectiveLandingQueryHandler"/>.
    /// </summary>
    public GetAdminEffectiveLandingQueryHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IAdminSecurityService adminSecurityService,
        IMenuItemRepository menuItemRepository,
        IRoleMenuItemRepository roleMenuItemRepository,
        ITenantMenuOverrideRepository overrideRepository,
        IWorkspaceRepository workspaceRepository,
        IFeatureChecker featureChecker,
        ISovereignAccountRepository sovereignRepository,
        ILocalizer localizer,
        AdminLandingResolutionService? landingResolutionService = null,
        IAdminPermissionCache? permissionCache = null,
        IMenuAccessEvaluator? evaluator = null,
        ITenantMembershipRepository? membershipRepository = null,
        IRoleRepository? roleRepository = null,
        ITenantHierarchyService? tenantHierarchyService = null,
        ITenantMembershipContextResolver? membershipContextResolver = null,
        ISubscriptionStatusProvider? subscriptionStatusProvider = null,
        IRoleWorkspaceEntryPolicyRepository? roleWorkspaceEntryPolicyRepository = null,
        IAdminWorkspaceEntryPreferenceRepository? adminWorkspaceEntryPreferenceRepository = null,
        IWorkspaceEntryDiagnosticsService? workspaceEntryDiagnosticsService = null
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _adminSecurityService = adminSecurityService;
        _menuItemRepository = menuItemRepository;
        _roleMenuItemRepository = roleMenuItemRepository;
        _overrideRepository = overrideRepository;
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
        _adminWorkspaceEntryPreferenceRepository = adminWorkspaceEntryPreferenceRepository;
        _workspaceEntryDiagnosticsService = workspaceEntryDiagnosticsService;
    }

    /// <inheritdoc />
    public async Task<Result<EffectiveLandingDiagnosticResponse>> Handle(
        GetAdminEffectiveLandingQuery request,
        CancellationToken ct
    )
    {
        var adminId = _idEncryption.TryDecrypt(request.AdminId);
        if (adminId is null || adminId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }

        var admin = await _adminRepository.GetWithRolesAsync(adminId.Value, ct);
        if (admin is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var tenantResolution = await ResolveEffectiveTenantForCallerAsync(admin, request, ct);
        if (tenantResolution.IsFailure)
            return tenantResolution.Error!;

        var (effectiveTenantId, accessibleTenantIds) = tenantResolution.Value;
        var tokenData = _adminSecurityService.ExtractTokenData(admin);
        var targetContext = await ResolveTargetContextAsync(
            admin,
            effectiveTenantId,
            tokenData,
            ct
        );

        var evaluation = await MenuAccessEvaluationLoader.LoadAndEvaluateAsync(
            adminId: admin.Id,
            effectiveTenantId: effectiveTenantId,
            claimTenantId: admin.TenantId,
            isSuperAdmin: targetContext.IsSuperAdmin,
            isSystemProtectedAdmin: targetContext.IsSystemProtectedAdmin,
            permissions: targetContext.Permissions,
            menuItemRepository: _menuItemRepository,
            workspaceRepository: _workspaceRepository,
            featureChecker: _featureChecker,
            roleMenuItemRepository: _roleMenuItemRepository,
            overrideRepository: _overrideRepository,
            adminRepository: _adminRepository,
            permissionCache: _permissionCache,
            evaluator: _evaluator,
            ct: ct,
            isMembershipContext: targetContext.IsMembershipContext,
            membershipRepository: _membershipRepository,
            roleRepository: _roleRepository,
            includeScopedRoles: true,
            tenantHierarchyService: _tenantHierarchyService,
            roleWorkspaceEntryPolicyRepository: _roleWorkspaceEntryPolicyRepository,
            adminWorkspaceEntryPreferenceRepository: _adminWorkspaceEntryPreferenceRepository
        );

        string? subscriptionStatus = null;
        if (
            effectiveTenantId.HasValue
            && !targetContext.IsSuperAdmin
            && !targetContext.IsSystemProtectedAdmin
            && _subscriptionStatusProvider is not null
        )
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                effectiveTenantId.Value,
                ct
            );
            subscriptionStatus = subInfo?.Status;
        }

        var pref = await _sovereignRepository.GetPreferenceReadOnlyAsync(admin.Id, ct);
        var resolver =
            _landingResolutionService
            ?? new AdminLandingResolutionService(
                NullLogger<AdminLandingResolutionService>.Instance
            );

        var outcome = resolver.ResolveWithTrace(
            evaluation: evaluation,
            preference: pref,
            effectiveTenantId: effectiveTenantId,
            claimTenantId: admin.TenantId,
            isSuperAdmin: targetContext.IsSuperAdmin,
            isSystemProtectedAdmin: targetContext.IsSystemProtectedAdmin,
            isMembershipContext: targetContext.IsMembershipContext,
            includeCandidateTrace: true,
            mustChangePassword: admin.MustChangePassword,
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
            isSuperAdminImmune: outcome.IsPlatformSuperAdmin || outcome.IsTenantSuperAdmin,
            workspaceKeyFilter: request.WorkspaceKey,
            accessibleTenantIds: accessibleTenantIds
        );

        var contextKey = effectiveTenantId?.ToString("D") ?? "platform";
        return new EffectiveLandingDiagnosticResponse(
            AdminId: request.AdminId,
            EffectiveTenantId: effectiveTenantId.HasValue
                ? _idEncryption.Encrypt(effectiveTenantId.Value)
                : null,
            ActiveContextKey: contextKey,
            IsPlatformSuperAdmin: outcome.IsPlatformSuperAdmin,
            IsTenantSuperAdmin: outcome.IsTenantSuperAdmin,
            IsMembershipContext: targetContext.IsMembershipContext,
            ActivePreferenceTarget: outcome.ActivePreferenceTarget,
            Landing: scopedLanding,
            RoleCandidates: scopedRoleCandidates,
            WorkspaceEntries: workspaceEntries
        );
    }
}

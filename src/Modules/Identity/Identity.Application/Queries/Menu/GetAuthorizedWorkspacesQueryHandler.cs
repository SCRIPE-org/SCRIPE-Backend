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
    private readonly IAdminWorkspacePinRepository _pinRepository;
    private readonly IRoleMenuItemRepository? _roleMenuItemRepository;
    private readonly ITenantMenuOverrideRepository? _overrideRepository;
    private readonly IAdminRepository? _adminRepository;
    private readonly IAdminPermissionCache? _permissionCache;
    private readonly IMenuAccessEvaluator? _evaluator;
    private readonly ITenantMembershipRepository? _membershipRepository;
    private readonly IRoleRepository? _roleRepository;
    private readonly ITenantHierarchyService? _tenantHierarchyService;
    private readonly IRoleWorkspaceEntryPolicyRepository? _roleWorkspaceEntryPolicyRepository;
    private readonly IAdminWorkspaceEntryPreferenceRepository? _adminWorkspaceEntryPreferenceRepository;
    private readonly AdminLandingResolutionService? _landingResolutionService;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAuthorizedWorkspacesQueryHandler"/>.
    /// </summary>
    public GetAuthorizedWorkspacesQueryHandler(
        IWorkspaceRepository workspaceRepository,
        IMenuItemRepository menuItemRepository,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IIdEncryptionService idEncryption,
        IAdminWorkspacePinRepository pinRepository,
        IRoleMenuItemRepository? roleMenuItemRepository = null,
        ITenantMenuOverrideRepository? overrideRepository = null,
        IAdminRepository? adminRepository = null,
        IAdminPermissionCache? permissionCache = null,
        IMenuAccessEvaluator? evaluator = null,
        ITenantMembershipRepository? membershipRepository = null,
        IRoleRepository? roleRepository = null,
        ITenantHierarchyService? tenantHierarchyService = null,
        IRoleWorkspaceEntryPolicyRepository? roleWorkspaceEntryPolicyRepository = null,
        IAdminWorkspaceEntryPreferenceRepository? adminWorkspaceEntryPreferenceRepository = null,
        AdminLandingResolutionService? landingResolutionService = null
    )
    {
        _workspaceRepository = workspaceRepository;
        _menuItemRepository = menuItemRepository;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _idEncryption = idEncryption;
        _pinRepository = pinRepository;
        _roleMenuItemRepository = roleMenuItemRepository;
        _overrideRepository = overrideRepository;
        _adminRepository = adminRepository;
        _permissionCache = permissionCache;
        _evaluator = evaluator;
        _membershipRepository = membershipRepository;
        _roleRepository = roleRepository;
        _tenantHierarchyService = tenantHierarchyService;
        _roleWorkspaceEntryPolicyRepository = roleWorkspaceEntryPolicyRepository;
        _adminWorkspaceEntryPreferenceRepository = adminWorkspaceEntryPreferenceRepository;
        _landingResolutionService = landingResolutionService;
    }

    /// <summary>
    /// Returns authorized workspaces for the current admin and context.
    /// </summary>
    public async Task<Result<IReadOnlyList<WorkspaceStub>>> Handle(
        GetAuthorizedWorkspacesQuery request,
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
            includeScopedRoles: true,
            tenantHierarchyService: _tenantHierarchyService,
            roleWorkspaceEntryPolicyRepository: _roleWorkspaceEntryPolicyRepository,
            adminWorkspaceEntryPreferenceRepository: _adminWorkspaceEntryPreferenceRepository
        );

        var pins = (
            _currentUser.Id is Guid adminId
                ? await _pinRepository.GetByAdminIdAsync(adminId, adminTenantId, ct)
                : null
        ) ?? [];
        var pinDict = pins.ToDictionary(p => p.WorkspaceId, p => p.SortOrder);

        // Read-only default pin projection on GET: when a brand-new admin has never pinned or
        // unpinned any workspace (!HasAnyPinsAsync), project the first unlocked accessible workspace
        // as pinned in memory instead of issuing an INSERT + SaveChanges on HTTP GET.
        if (
            pins.Count == 0
            && _currentUser.Id is Guid firstPinAdminId
            && !_currentUser.IsImpersonating
            && !await _pinRepository.HasAnyPinsAsync(firstPinAdminId, adminTenantId, ct)
        )
        {
            var defaultPinnedWorkspace = evaluation
                .Workspaces.Where(w => w.IsIncludedInRail && !w.IsLocked)
                .OrderBy(w => w.Workspace.SortOrder)
                .ThenBy(w => w.Workspace.Key, StringComparer.Ordinal)
                .FirstOrDefault();

            if (defaultPinnedWorkspace is not null)
            {
                pinDict[defaultPinnedWorkspace.Workspace.Id] = 0;
            }
        }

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

        var hasTenantContext = adminTenantId.HasValue;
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
                    isSuperAdminImmune,
                    includeCandidateTrace: false,
                    adminId: _currentUser.Id,
                    effectiveTenantId: adminTenantId,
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

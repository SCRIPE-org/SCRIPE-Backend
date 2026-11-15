using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Handles <see cref="GetAuthorizedNavigationQuery"/> via the shared <see cref="IMenuAccessEvaluator"/>.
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
        IMenuAccessEvaluator? evaluator = null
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
    }

    /// <summary>
    /// Builds authorized sidebar navigation groups and trees for the active admin and context.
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
            ct: ct
        );

        var pins =
            (
                _currentUser.Id is Guid pinAdminId
                    ? await _pinRepository.GetByAdminIdAsync(pinAdminId, adminTenantId, ct)
                    : null
            ) ?? [];
        var pinDict = pins.ToDictionary(p => p.WorkspaceId, p => p.SortOrder);

        if (!string.IsNullOrWhiteSpace(request.WorkspaceKey))
        {
            return BuildJitWorkspaceResponse(
                evaluation,
                request.WorkspaceKey,
                pinDict,
                adminPermissions,
                bypassesPbac
            );
        }

        return BuildBootstrapResponse(evaluation, pinDict, adminPermissions, bypassesPbac);
    }
}

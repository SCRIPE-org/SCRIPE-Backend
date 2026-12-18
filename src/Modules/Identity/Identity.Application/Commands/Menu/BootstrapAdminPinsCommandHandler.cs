using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Services;
using Identity.Application.Abstractions;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Handler for BootstrapAdminPinsCommand.
///
/// Auto-pins the admin's first ACCESSIBLE workspace if they have no pins in the current
/// tenant context. Uses the 5-gate visibility pipeline to determine which workspace is
/// first — a CRM-only admin auto-pins CRM, not the admin workspace they can't see.
/// Pins are bootstrapped per-context (platform-level and per-tenant),
/// so the first drill into a new tenant auto-creates the workspace pin for that context.
/// Idempotent — safe to call on every login (no-op when pins already exist for this context).
/// Race-condition safe — unique index prevents duplicate pins; DbUpdateException is swallowed.
///
/// Returns true if a pin was created, false if the admin already had pins (no-op).
/// </summary>
public sealed class BootstrapAdminPinsCommandHandler
    : IRequestHandler<BootstrapAdminPinsCommand, Result<bool>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IAdminWorkspacePinRepository _pinRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IFeatureChecker _featureChecker;
    private readonly ICacheService? _cacheService;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly IMenuAccessEvaluationService? _menuEvaluationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="BootstrapAdminPinsCommandHandler"/> class.
    /// </summary>
    public BootstrapAdminPinsCommandHandler(
        ICurrentUser currentUser,
        IWorkspaceRepository workspaceRepository,
        IMenuItemRepository menuItemRepository,
        IAdminWorkspacePinRepository pinRepository,
        IIdentityUnitOfWork unitOfWork,
        IFeatureChecker featureChecker,
        ICacheService? cacheService = null,
        INavigationCacheStampService? navCacheStampService = null,
        IMenuAccessEvaluationService? menuEvaluationService = null
    )
    {
        _currentUser = currentUser;
        _workspaceRepository = workspaceRepository;
        _menuItemRepository = menuItemRepository;
        _pinRepository = pinRepository;
        _unitOfWork = unitOfWork;
        _featureChecker = featureChecker;
        _cacheService = cacheService;
        _navCacheStampService = navCacheStampService;
        _menuEvaluationService = menuEvaluationService;
    }

    /// <summary>
    /// Handles the bootstrap admin pins operation.
    /// </summary>
    public async Task<Result<bool>> Handle(BootstrapAdminPinsCommand request, CancellationToken ct)
    {
        // Must be authenticated
        if (_currentUser.Id is not Guid adminId)
            return false; // Anonymous — nothing to bootstrap

        // Impersonation sessions are strictly read-only for persisted admin workspace pins
        if (_currentUser.IsImpersonating)
            return false;

        // Fast-path: admin already has pins for this context → no-op
        var tenantContext = _currentUser.TenantId;
        var hasExisting = await _pinRepository.HasAnyPinsAsync(adminId, tenantContext, ct);
        if (hasExisting)
            return false;

        var firstAccessible = await DefaultPinnedWorkspaceSelector.ResolveVirtualDefaultAsync(
            _menuEvaluationService,
            adminId,
            tenantContext,
            _currentUser.ClaimTenantId,
            _currentUser.IsSuperAdmin,
            _currentUser.IsSystemProtectedAdmin,
            _currentUser.Permissions,
            _currentUser.IsMembershipContext,
            _workspaceRepository,
            _menuItemRepository,
            _featureChecker,
            ct
        );

        if (firstAccessible == null)
            return false; // No accessible workspace — nothing to pin

        var newPin = AdminWorkspacePin.Create(
            adminId,
            tenantContext,
            firstAccessible.Id,
            sortOrder: 0
        );

        try
        {
            await _pinRepository.AddAsync(newPin, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            var stampService = _navCacheStampService
                ?? (
                    _cacheService is not null
                        ? new NavigationCacheStampService(_cacheService)
                        : null
                );
            if (stampService is not null)
            {
                await stampService.BumpUserAsync(adminId, ct);
            }

            return true;
        }
        catch (Exception ex) when (DefaultPinnedWorkspaceSelector.IsDuplicateKeyException(ex))
        {
            // Race condition swallowed — pin was created by a concurrent request.
            return false;
        }
    }
}

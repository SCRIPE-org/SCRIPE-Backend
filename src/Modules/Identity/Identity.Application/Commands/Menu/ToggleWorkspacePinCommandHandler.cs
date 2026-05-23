using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using AstraFlow.Mediator;

namespace Identity.Application.Commands.Menu;

public sealed class ToggleWorkspacePinCommandHandler : IRequestHandler<ToggleWorkspacePinCommand, Result<TogglePinResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IAdminWorkspacePinRepository _pinRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IFeatureFlagService _featureFlagService;
    private readonly IFeatureChecker _featureChecker;

    public ToggleWorkspacePinCommandHandler(
        ICurrentUser currentUser,
        IWorkspaceRepository workspaceRepository,
        IAdminWorkspacePinRepository pinRepository,
        IIdentityUnitOfWork unitOfWork,
        IFeatureFlagService featureFlagService,
        IFeatureChecker featureChecker
    )
    {
        _currentUser = currentUser;
        _workspaceRepository = workspaceRepository;
        _pinRepository = pinRepository;
        _unitOfWork = unitOfWork;
        _featureFlagService = featureFlagService;
        _featureChecker = featureChecker;
    }

    public async Task<Result<TogglePinResponse>> Handle(ToggleWorkspacePinCommand request, CancellationToken ct)
    {
        // Guard: must be authenticated as an admin
        if (_currentUser.Id is not Guid adminId)
            return Error.Forbidden("auth.notAuthenticated", "You must be authenticated to pin workspaces.");

        // 1. Validate the workspace exists
        var workspace = await _workspaceRepository.GetByKeyAsync(request.WorkspaceKey, ct);
        if (workspace == null)
            return Error.NotFound("workspace.notFound", "Workspace not found.");

        // 2. Access-control check: module workspaces with a FeatureFlag require the tenant to have
        //    that feature licensed. Admins cannot pin workspaces they don't have access to.
        if (workspace.Type == WorkspaceType.Module && !string.IsNullOrEmpty(workspace.FeatureFlag))
        {
            var tenantId = _currentUser.TenantId;

            // Without tenant context (platform admin before drill-down), all module workspaces are locked.
            if (!tenantId.HasValue)
                return Error.Forbidden("workspace.locked", "You do not have access to this workspace.");

            // Check config override first, then subscription licensing
            var isUnlocked =
                _featureFlagService.IsEnabledForTenant(workspace.FeatureFlag, tenantId)
                || await _featureChecker.IsEnabledAsync(tenantId.Value, workspace.FeatureFlag, ct);

            if (!isUnlocked)
                return Error.Forbidden("workspace.locked", "You do not have access to this workspace.");
        }

        // 3. Check current pin state (scoped to current tenant context)
        var tenantContext = _currentUser.TenantId;
        var existingPin = await _pinRepository.GetAsync(adminId, tenantContext, workspace.Id, ct);

        if (existingPin != null)
        {
            // Unpin — hard delete (pins are ephemeral preferences, not business data)
            _pinRepository.Remove(existingPin);
            await _unitOfWork.SaveChangesAsync(ct);
            return new TogglePinResponse(IsPinned: false, PinSortOrder: null);
        }

        // Pin — get next sort order and create the pin (scoped to tenant context)
        var nextSortOrder = await _pinRepository.GetNextSortOrderAsync(adminId, tenantContext, ct);
        var newPin = AdminWorkspacePin.Create(adminId, tenantContext, workspace.Id, nextSortOrder);

        try
        {
            await _pinRepository.AddAsync(newPin, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (IsDuplicateKeyException(ex))
        {
            var existingAfterRace = await _pinRepository.GetAsync(adminId, tenantContext, workspace.Id, ct);
            return new TogglePinResponse(
                IsPinned: true,
                PinSortOrder: existingAfterRace?.SortOrder
            );
        }

        return new TogglePinResponse(IsPinned: true, PinSortOrder: nextSortOrder);
    }

    /// <summary>
    /// Returns true if the exception (or any InnerException in its chain) indicates
    /// a unique/primary-key constraint violation.
    ///
    /// EF Core wraps the provider exception inside DbUpdateException, so the
    /// unique-key keywords live in InnerException.Message (SqlException, NpgsqlException,
    /// OracleException) — NOT in the outer DbUpdateException.Message which always
    /// says "An error occurred while saving the entity changes".
    /// </summary>
    private static bool IsDuplicateKeyException(Exception ex)
    {
        var current = ex;
        while (current != null)
        {
            var msg = current.Message;
            if (msg.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("unique", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("IX_AdminWorkspacePins", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("UNIQUE constraint", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("duplicate key", StringComparison.OrdinalIgnoreCase))
                return true;
            current = current.InnerException;
        }
        return false;
    }
}

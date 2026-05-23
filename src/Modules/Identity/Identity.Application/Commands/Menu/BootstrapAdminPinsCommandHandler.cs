using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using AstraFlow.Mediator;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Handler for BootstrapAdminPinsCommand.
///
/// Auto-pins the admin's first Admin-type workspace if they have no pins in the current
/// tenant context. Pins are bootstrapped per-context (platform-level and per-tenant),
/// so the first drill into a new tenant auto-creates the admin workspace pin for that context.
/// Idempotent — safe to call on every login (no-op when pins already exist for this context).
/// Race-condition safe — unique index prevents duplicate pins; DbUpdateException is swallowed.
///
/// Returns true if a pin was created, false if the admin already had pins (no-op).
/// </summary>
public sealed class BootstrapAdminPinsCommandHandler : IRequestHandler<BootstrapAdminPinsCommand, Result<bool>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IAdminWorkspacePinRepository _pinRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public BootstrapAdminPinsCommandHandler(
        ICurrentUser currentUser,
        IWorkspaceRepository workspaceRepository,
        IAdminWorkspacePinRepository pinRepository,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _currentUser = currentUser;
        _workspaceRepository = workspaceRepository;
        _pinRepository = pinRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(BootstrapAdminPinsCommand request, CancellationToken ct)
    {
        // Must be authenticated
        if (_currentUser.Id is not Guid adminId)
            return false; // Anonymous — nothing to bootstrap

        // Fast-path: admin already has pins for this context → no-op
        var tenantContext = _currentUser.TenantId;
        var hasExisting = await _pinRepository.HasAnyPinsAsync(adminId, tenantContext, ct);
        if (hasExisting)
            return false;

        // Find the first Admin-type workspace appropriate for the current context to auto-pin
        var workspaces = await _workspaceRepository.GetAllEnabledAsync(ct);
        var hasTenantContext = tenantContext.HasValue;
        var defaultAdminWorkspace = workspaces
            .Where(w => w.Type == WorkspaceType.Admin)
            .Where(w =>
                w.ContextScope == WorkspaceContextScope.Both ||
                (hasTenantContext && w.ContextScope == WorkspaceContextScope.TenantOnly) ||
                (!hasTenantContext && w.ContextScope == WorkspaceContextScope.PlatformOnly)
            )
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.Key)
            .FirstOrDefault();

        if (defaultAdminWorkspace == null)
            return false; // No admin workspace seeded yet — nothing to pin

        var newPin = AdminWorkspacePin.Create(adminId, tenantContext, defaultAdminWorkspace.Id, sortOrder: 0);

        try
        {
            await _pinRepository.AddAsync(newPin, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return true;
        }
        catch (Exception ex) when (IsDuplicateKeyException(ex))
        {
            // Race condition swallowed — pin was created by a concurrent request.
            return false;
        }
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

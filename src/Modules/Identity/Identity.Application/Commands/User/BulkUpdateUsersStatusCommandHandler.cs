using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkUpdateUsersStatusCommand"/>.
/// Coordinates mutations and saves modifications into repository storage.
/// </summary>
public sealed class BulkUpdateUsersStatusCommandHandler
    : IRequestHandler<BulkUpdateUsersStatusCommand, Result<int>>
{
    private readonly IUserRepository _userRepository;
    private readonly IAuditService _auditService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// Initializes a new instance of <see cref="BulkUpdateUsersStatusCommandHandler"/>.
    /// </summary>
    public BulkUpdateUsersStatusCommandHandler(
        IUserRepository userRepository,
        IAuditService auditService,
        IUserPermissionCache permissionCache,
        IDataScopeService dataScopeService
    )
    {
        _userRepository = userRepository;
        _auditService = auditService;
        _permissionCache = permissionCache;
        _dataScopeService = dataScopeService;
    }

    /// <summary>
    /// Bulk activates or deactivates matching operator accounts within accessible tenant scope.
    /// </summary>
    public async Task<Result<int>> Handle(
        BulkUpdateUsersStatusCommand request,
        CancellationToken ct
    )
    {
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.update",
            ct
        );
        var count = await _userRepository.BulkUpdateStatusAsync(
            ids: request.Ids,
            isActive: request.IsActive,
            protectTenantGuardians: true,
            search: request.Search,
            currentStatus: request.CurrentStatus,
            deactivationReason: request.IsActive ? null : "Manual", // H1: manual deactivation
            accessibleTenantIds: accessibleTenantIds,
            ct: ct
        );

        // Invalidate all caches on bulk deactivation (individual IDs not available)
        if (!request.IsActive && count > 0)
        {
            _permissionCache.InvalidateAll();
        }

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.BulkUserStatusUpdate,
            System.Text.Json.JsonSerializer.Serialize(
                new { UpdatedCount = count, IsActive = request.IsActive }
            ),
            ct
        );

        return count;
    }
}

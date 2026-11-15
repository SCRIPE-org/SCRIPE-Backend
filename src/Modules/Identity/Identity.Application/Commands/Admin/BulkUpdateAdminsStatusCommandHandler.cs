using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkUpdateAdminsStatusCommand"/>.
/// Coordinates mutations and saves modifications into repository storage.
/// </summary>
public sealed class BulkUpdateAdminsStatusCommandHandler
    : IRequestHandler<BulkUpdateAdminsStatusCommand, Result<int>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IAuditService _auditService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// Initializes a new instance of <see cref="BulkUpdateAdminsStatusCommandHandler"/>.
    /// </summary>
    public BulkUpdateAdminsStatusCommandHandler(
        IAdminRepository adminRepository,
        IAuditService auditService,
        IAdminPermissionCache permissionCache,
        IDataScopeService dataScopeService
    )
    {
        _adminRepository = adminRepository;
        _auditService = auditService;
        _permissionCache = permissionCache;
        _dataScopeService = dataScopeService;
    }

    /// <summary>
    /// Bulk activates or deactivates matching administrator accounts within accessible tenant scope.
    /// </summary>
    public async Task<Result<int>> Handle(
        BulkUpdateAdminsStatusCommand request,
        CancellationToken ct
    )
    {
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.update",
            ct
        );
        var count = await _adminRepository.BulkUpdateStatusAsync(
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
            AuditEventTypes.BulkAdminStatusUpdate,
            System.Text.Json.JsonSerializer.Serialize(
                new { UpdatedCount = count, IsActive = request.IsActive }
            ),
            ct
        );

        return count;
    }
}

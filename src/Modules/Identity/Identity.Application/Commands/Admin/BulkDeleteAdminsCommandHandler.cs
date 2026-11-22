using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkDeleteAdminsCommand"/> command.
/// Coordinates mutations and saves modifications into repository storage.
/// </summary>
public sealed class BulkDeleteAdminsCommandHandler
    : IRequestHandler<BulkDeleteAdminsCommand, Result<int>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IAuditService _auditService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// Initializes a new instance of the <see cref="BulkDeleteAdminsCommandHandler"/> class.
    /// </summary>
    public BulkDeleteAdminsCommandHandler(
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
    /// Handles the bulk delete admins operation.
    /// </summary>
    public async Task<Result<int>> Handle(BulkDeleteAdminsCommand request, CancellationToken ct)
    {
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.delete",
            ct
        );
        var count = await _adminRepository.BulkDeleteAsync(
            request.Ids,
            request.Search,
            request.IsActive,
            accessibleTenantIds,
            ct
        );

        // Immediately revoke all cached permissions (individual IDs not available)
        if (count > 0)
        {
            _permissionCache.InvalidateAll();
        }

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.BulkAdminDelete,
            System.Text.Json.JsonSerializer.Serialize(
                new { DeletedCount = count, HasSpecificIds = request.Ids != null }
            ),
            ct
        );

        return count;
    }
}

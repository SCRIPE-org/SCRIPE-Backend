using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkUpdateAdminsStatus"/> command.
/// Coordinates mutations and saves modifications into repository storage.
/// </summary>
public sealed class BulkUpdateAdminsStatusCommandHandler
    : IRequestHandler<BulkUpdateAdminsStatusCommand, Result<int>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IAuditService _auditService;
    private readonly IAdminPermissionCache _permissionCache;

    public BulkUpdateAdminsStatusCommandHandler(
        IAdminRepository adminRepository,
        IAuditService auditService,
        IAdminPermissionCache permissionCache
    )
    {
        _adminRepository = adminRepository;
        _auditService = auditService;
        _permissionCache = permissionCache;
    }

    public async Task<Result<int>> Handle(
        BulkUpdateAdminsStatusCommand request,
        CancellationToken ct
    )
    {
        var count = await _adminRepository.BulkUpdateStatusAsync(
            request.Ids,
            request.IsActive,
            request.Search,
            request.CurrentStatus,
            deactivationReason: request.IsActive ? null : "Manual", // H1: manual deactivation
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

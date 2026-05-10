using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

public sealed class BulkDeleteAdminsCommandHandler : ICommandHandler<BulkDeleteAdminsCommand, int>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IAuditService _auditService;
    private readonly IAdminPermissionCache _permissionCache;

    public BulkDeleteAdminsCommandHandler(
        IAdminRepository adminRepository,
        IAuditService auditService,
        IAdminPermissionCache permissionCache
    )
    {
        _adminRepository = adminRepository;
        _auditService = auditService;
        _permissionCache = permissionCache;
    }

    public async Task<Result<int>> Handle(BulkDeleteAdminsCommand request, CancellationToken ct)
    {
        var count = await _adminRepository.BulkDeleteAsync(
            request.Ids,
            request.Search,
            request.IsActive,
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

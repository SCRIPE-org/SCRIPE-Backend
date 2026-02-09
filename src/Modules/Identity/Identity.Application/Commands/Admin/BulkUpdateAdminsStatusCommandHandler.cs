using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

public sealed class BulkUpdateAdminsStatusCommandHandler
    : ICommandHandler<BulkUpdateAdminsStatusCommand, int>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IAuditService _auditService;

    public BulkUpdateAdminsStatusCommandHandler(
        IAdminRepository adminRepository,
        IAuditService auditService
    )
    {
        _adminRepository = adminRepository;
        _auditService = auditService;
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
            ct
        );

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

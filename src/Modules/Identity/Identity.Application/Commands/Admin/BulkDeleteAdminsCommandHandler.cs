using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

public sealed class BulkDeleteAdminsCommandHandler : ICommandHandler<BulkDeleteAdminsCommand, int>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IAuditService _auditService;

    public BulkDeleteAdminsCommandHandler(
        IAdminRepository adminRepository,
        IAuditService auditService
    )
    {
        _adminRepository = adminRepository;
        _auditService = auditService;
    }

    public async Task<Result<int>> Handle(BulkDeleteAdminsCommand request, CancellationToken ct)
    {
        var count = await _adminRepository.BulkDeleteAsync(
            request.Ids,
            request.Search,
            request.IsActive,
            ct
        );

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

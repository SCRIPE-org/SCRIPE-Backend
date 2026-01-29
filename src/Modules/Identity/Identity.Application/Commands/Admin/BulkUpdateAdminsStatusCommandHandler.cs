using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

public sealed class BulkUpdateAdminsStatusCommandHandler : ICommandHandler<BulkUpdateAdminsStatusCommand, int>
{
    private readonly IAdminRepository _adminRepository;

    public BulkUpdateAdminsStatusCommandHandler(IAdminRepository adminRepository)
    {
        _adminRepository = adminRepository;
    }

    public async Task<Result<int>> Handle(BulkUpdateAdminsStatusCommand request, CancellationToken ct)
    {
        var count = await _adminRepository.BulkUpdateStatusAsync(
            request.Ids,
            request.IsActive,
            request.Search,
            request.CurrentStatus,
            ct
        );

        return count;
    }
}

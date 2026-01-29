using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

public sealed class BulkDeleteAdminsCommandHandler : ICommandHandler<BulkDeleteAdminsCommand, int>
{
    private readonly IAdminRepository _adminRepository;

    public BulkDeleteAdminsCommandHandler(IAdminRepository adminRepository)
    {
        _adminRepository = adminRepository;
    }

    public async Task<Result<int>> Handle(BulkDeleteAdminsCommand request, CancellationToken ct)
    {
        var count = await _adminRepository.BulkDeleteAsync(
            request.Ids,
            request.Search,
            request.IsActive,
            ct
        );

        return count;
    }
}

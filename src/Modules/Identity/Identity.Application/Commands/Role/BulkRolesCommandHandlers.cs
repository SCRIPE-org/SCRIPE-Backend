using Core.Application.Abstractions;
using Identity.Domain.Interfaces;
using MediatR;

namespace Identity.Application.Commands.Role;

public class BulkDeleteRolesCommandHandler(IRoleRepository repository)
    : IRequestHandler<BulkDeleteRolesCommand, int>
{
    public async Task<int> Handle(
        BulkDeleteRolesCommand request,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request.Ids);
        if (request.Ids.Count == 0)
            return 0;

        // Note: RoleRepository.BulkDeleteAsync must ensure System roles and Default roles aren't deleted
        var count = await repository.BulkDeleteAsync(request.Ids, cancellationToken);
        return count;
    }
}

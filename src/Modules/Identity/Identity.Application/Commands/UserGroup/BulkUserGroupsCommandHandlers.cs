using Core.Application.Abstractions;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Interfaces;
using MediatR;

namespace Identity.Application.Commands.UserGroup;

public class BulkDeleteUserGroupsCommandHandler(IUserGroupRepository repository)
    : IRequestHandler<BulkDeleteUserGroupsCommand, int>
{
    public async Task<int> Handle(
        BulkDeleteUserGroupsCommand request,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request.Ids);
        if (request.Ids.Count == 0)
            return 0;

        var count = await repository.BulkDeleteAsync(request.Ids);
        return count;
    }
}

public class BulkUpdateUserGroupsStatusCommandHandler(IUserGroupRepository repository)
    : IRequestHandler<BulkUpdateUserGroupsStatusCommand, int>
{
    public async Task<int> Handle(
        BulkUpdateUserGroupsStatusCommand request,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request.Ids);
        if (request.Ids.Count == 0)
            return 0;

        var count = await repository.BulkUpdateStatusAsync(request.Ids, request.IsActive);
        return count;
    }
}

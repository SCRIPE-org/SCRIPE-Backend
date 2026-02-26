using Core.Application.Abstractions;
using Identity.Domain.Interfaces;
using MediatR;

namespace Identity.Application.Commands.Role;

public class BulkDeleteRolesCommandHandler(
    IRoleRepository repository,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser
) : IRequestHandler<BulkDeleteRolesCommand, int>
{
    public async Task<int> Handle(
        BulkDeleteRolesCommand request,
        CancellationToken cancellationToken
    )
    {
        // Feature gate: bulk operations must be enabled for this tenant
        if (currentUser.TenantId.HasValue)
        {
            var isEnabled = await featureChecker.IsEnabledAsync(
                currentUser.TenantId.Value,
                "Identity.BulkOperations.Enabled",
                cancellationToken
            );
            if (!isEnabled)
                throw new UnauthorizedAccessException(
                    "Bulk operations are not available for your plan."
                );
        }

        ArgumentNullException.ThrowIfNull(request.Ids);
        if (request.Ids.Count == 0)
            return 0;

        // Note: RoleRepository.BulkDeleteAsync must ensure System roles and Default roles aren't deleted
        var count = await repository.BulkDeleteAsync(request.Ids, cancellationToken);
        return count;
    }
}

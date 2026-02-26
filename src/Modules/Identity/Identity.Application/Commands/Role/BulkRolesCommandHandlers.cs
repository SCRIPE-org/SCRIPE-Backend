using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Domain.Interfaces;
using MediatR;

namespace Identity.Application.Commands.Role;

public class BulkDeleteRolesCommandHandler(
    IRoleRepository repository,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser,
    ILocalizer localizer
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
                throw new UnauthorizedAccessException(localizer["feature.bulkNotAvailable"]);
        }

        ArgumentNullException.ThrowIfNull(request.Ids);
        if (request.Ids.Count == 0)
            return 0;

        // Note: RoleRepository.BulkDeleteAsync must ensure System roles and Default roles aren't deleted
        var count = await repository.BulkDeleteAsync(request.Ids, cancellationToken);
        return count;
    }
}

using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;
using AstraFlow.Mediator;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handles the execution of the <see cref="BulkDeleteRoles"/> command.
/// </summary>
public sealed class BulkDeleteRolesCommandHandler(
    IRoleRepository repository,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser,
    ILocalizer localizer
) : IRequestHandler<BulkDeleteRolesCommand, Result<int>>
{
    public async Task<Result<int>> Handle(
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
                return Error.Forbidden(localizer["feature.bulkNotAvailable"]);
        }

        ArgumentNullException.ThrowIfNull(request.Ids);
        if (request.Ids.Count == 0)
            return 0;

        // Note: RoleRepository.BulkDeleteAsync must ensure System roles and Default roles aren't deleted
        var count = await repository.BulkDeleteAsync(request.Ids, cancellationToken);
        return count;
    }
}

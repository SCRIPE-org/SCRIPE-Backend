using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkDeleteRolesCommand"/> command.
/// Integrates with localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class BulkDeleteRolesCommandHandler(
    IRoleRepository repository,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser,
    ILocalizer localizer
) : IRequestHandler<BulkDeleteRolesCommand, Result<int>>
{
    /// <summary>
    /// Handles the bulk delete roles operation.
    /// </summary>
    public async Task<Result<int>> Handle(
        BulkDeleteRolesCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!currentUser.HasPermissionForTenant("roles.delete", currentUser.TenantId))
            return Error.Forbidden(localizer["authorization.forbidden"]);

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

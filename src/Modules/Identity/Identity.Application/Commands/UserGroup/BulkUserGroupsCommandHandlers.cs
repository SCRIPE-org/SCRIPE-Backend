using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkDeleteUserGroups"/> command.
/// Integrates with ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class BulkDeleteUserGroupsCommandHandler(
    IUserGroupRepository repository,
    IIdEncryptionService idEncryption,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser,
    ILocalizer localizer
) : IRequestHandler<BulkDeleteUserGroupsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(
        BulkDeleteUserGroupsCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!currentUser.HasPermissionForTenant("user_groups.delete", currentUser.TenantId))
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

        var decryptedIds = request
            .Ids.Select(idEncryption.Decrypt)
            .Where(id => id != Guid.Empty)
            .ToList();

        if (decryptedIds.Count == 0)
            return 0;

        var count = await repository.BulkDeleteAsync(decryptedIds, request.CascadeAdmins);
        return count;
    }
}

/// <summary>
/// Executes the business operations for processing the <see cref="BulkUpdateUserGroupsStatus"/> command.
/// Integrates with ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class BulkUpdateUserGroupsStatusCommandHandler(
    IUserGroupRepository repository,
    IIdEncryptionService idEncryption,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser,
    ILocalizer localizer
) : IRequestHandler<BulkUpdateUserGroupsStatusCommand, Result<int>>
{
    public async Task<Result<int>> Handle(
        BulkUpdateUserGroupsStatusCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!currentUser.HasPermissionForTenant("user_groups.update", currentUser.TenantId))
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

        var decryptedIds = request
            .Ids.Select(idEncryption.Decrypt)
            .Where(id => id != Guid.Empty)
            .ToList();

        if (decryptedIds.Count == 0)
            return 0;

        var count = await repository.BulkUpdateStatusAsync(
            decryptedIds,
            request.IsActive,
            request.CascadeAdmins
        );
        return count;
    }
}

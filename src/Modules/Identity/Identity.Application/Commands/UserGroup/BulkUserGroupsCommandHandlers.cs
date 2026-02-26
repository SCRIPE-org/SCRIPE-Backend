using Core.Application.Abstractions;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Interfaces;
using MediatR;

namespace Identity.Application.Commands.UserGroup;

public class BulkDeleteUserGroupsCommandHandler(
    IUserGroupRepository repository,
    IIdEncryptionService idEncryption,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser
) : IRequestHandler<BulkDeleteUserGroupsCommand, int>
{
    public async Task<int> Handle(
        BulkDeleteUserGroupsCommand request,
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

public class BulkUpdateUserGroupsStatusCommandHandler(
    IUserGroupRepository repository,
    IIdEncryptionService idEncryption,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser
) : IRequestHandler<BulkUpdateUserGroupsStatusCommand, int>
{
    public async Task<int> Handle(
        BulkUpdateUserGroupsStatusCommand request,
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

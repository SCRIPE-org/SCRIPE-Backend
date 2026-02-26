using Core.Application.Abstractions;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using MediatR;

namespace Identity.Application.Commands.UserGroup;

public class BulkDeleteAllUserGroupsCommandHandler(
    IUserGroupRepository repository,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser
) : IRequestHandler<BulkDeleteAllUserGroupsCommand, int>
{
    public async Task<int> Handle(
        BulkDeleteAllUserGroupsCommand request,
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

        ArgumentNullException.ThrowIfNull(request.Filter);

        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.Filter.TenantId))
        {
            if (!Guid.TryParse(request.Filter.TenantId, out var parsedTenantId))
                throw new ArgumentException("Invalid TenantId format.");
            tenantId = parsedTenantId;
        }

        var (items, _) = await repository.GetPagedAsync(
            page: 1,
            pageSize: int.MaxValue,
            tenantId: tenantId,
            search: request.Filter.Search,
            isActive: request.Filter.IsActive,
            ct: cancellationToken
        );

        var ids = items.Select(x => x.Id).ToList();
        if (ids.Count == 0)
            return 0;

        return await repository.BulkDeleteAsync(ids, request.CascadeAdmins, cancellationToken);
    }
}

public class BulkUpdateAllUserGroupsStatusCommandHandler(
    IUserGroupRepository repository,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser
) : IRequestHandler<BulkUpdateAllUserGroupsStatusCommand, int>
{
    public async Task<int> Handle(
        BulkUpdateAllUserGroupsStatusCommand request,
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

        ArgumentNullException.ThrowIfNull(request.Filter);

        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.Filter.TenantId))
        {
            if (!Guid.TryParse(request.Filter.TenantId, out var parsedTenantId))
                throw new ArgumentException("Invalid TenantId format.");
            tenantId = parsedTenantId;
        }

        var (items, _) = await repository.GetPagedAsync(
            page: 1,
            pageSize: int.MaxValue,
            tenantId: tenantId,
            search: request.Filter.Search,
            isActive: request.Filter.IsActive,
            ct: cancellationToken
        );

        var ids = items.Select(x => x.Id).ToList();
        if (ids.Count == 0)
            return 0;

        return await repository.BulkUpdateStatusAsync(
            ids,
            request.IsActive,
            request.CascadeAdmins,
            cancellationToken
        );
    }
}

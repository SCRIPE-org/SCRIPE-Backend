using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using AstraFlow.Mediator;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkDeleteAllUserGroups"/> command.
/// Integrates with localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class BulkDeleteAllUserGroupsCommandHandler(
    IUserGroupRepository repository,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser,
    ILocalizer localizer
) : IRequestHandler<BulkDeleteAllUserGroupsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(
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
                return Error.Forbidden(localizer["feature.bulkNotAvailable"]);
        }

        ArgumentNullException.ThrowIfNull(request.Filter);

        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.Filter.TenantId))
        {
            if (!Guid.TryParse(request.Filter.TenantId, out var parsedTenantId))
                return Error.Validation(ErrorCodes.InvalidId, "Invalid TenantId format.");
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

/// <summary>
/// Executes the business operations for processing the <see cref="BulkUpdateAllUserGroupsStatus"/> command.
/// Integrates with localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class BulkUpdateAllUserGroupsStatusCommandHandler(
    IUserGroupRepository repository,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser,
    ILocalizer localizer
) : IRequestHandler<BulkUpdateAllUserGroupsStatusCommand, Result<int>>
{
    public async Task<Result<int>> Handle(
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
                return Error.Forbidden(localizer["feature.bulkNotAvailable"]);
        }

        ArgumentNullException.ThrowIfNull(request.Filter);

        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.Filter.TenantId))
        {
            if (!Guid.TryParse(request.Filter.TenantId, out var parsedTenantId))
                return Error.Validation(ErrorCodes.InvalidId, "Invalid TenantId format.");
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

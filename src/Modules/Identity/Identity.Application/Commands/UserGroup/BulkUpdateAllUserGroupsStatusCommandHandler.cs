using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkUpdateAllUserGroupsStatusCommand"/> command.
/// Integrates with localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class BulkUpdateAllUserGroupsStatusCommandHandler(
    IUserGroupRepository repository,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser,
    ILocalizer localizer,
    IDataScopeService dataScopeService,
    IAdminRepository? adminRepository = null,
    IAdminPermissionCache? permissionCache = null
) : IRequestHandler<BulkUpdateAllUserGroupsStatusCommand, Result<int>>
{
    /// <summary>
    /// Handles bulk active-status updates for all user groups matching optional filters.
    /// </summary>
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

        var permission = "user_groups.update";
        if (!currentUser.HasPermissionForTenant(permission, tenantId ?? currentUser.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, "Tenant not found");

        if (
            request.CascadeAdmins
            && !currentUser.IsSystemProtectedAdmin
            && !currentUser.HasPermissionForTenant(
                "admins.update",
                tenantId ?? currentUser.TenantId
            )
        )
            return Error.Forbidden(localizer["authorization.forbidden"]);

        var accessibleTenantIds = await dataScopeService.GetAccessibleTenantIdsAsync(
            permission,
            cancellationToken
        );
        if (!tenantId.HasValue && accessibleTenantIds is null && currentUser.TenantId.HasValue)
            tenantId = currentUser.TenantId;

        if (!tenantId.HasValue && accessibleTenantIds is null && !currentUser.CanAccessTenant(null))
            return Error.NotFound(ErrorCodes.NotFound, "User groups not found");

        if (
            tenantId.HasValue
            && accessibleTenantIds != null
            && !accessibleTenantIds.Contains(tenantId.Value)
        )
            return Error.NotFound(ErrorCodes.NotFound, "Tenant not found");

        var ids = new List<Guid>();
        var page = 1;
        IReadOnlyList<Identity.Domain.Entities.UserGroup> items;
        do
        {
            (items, _) = await repository.GetPagedAsync(
                page: page,
                pageSize: 100,
                tenantId: tenantId,
                search: request.Filter.Search,
                isActive: request.Filter.IsActive,
                accessibleTenantIds: tenantId.HasValue ? null : accessibleTenantIds,
                ct: cancellationToken
            );

            ids.AddRange(items.Select(x => x.Id));
            page++;
        } while (items.Count == 100);

        if (ids.Count == 0)
            return 0;

        if (
            request.CascadeAdmins
            && !currentUser.IsSystemProtectedAdmin
            && adminRepository != null
            && currentUser.Id.HasValue
        )
        {
            var caller = await adminRepository.GetWithRolesAsync(
                currentUser.Id.Value,
                cancellationToken
            );
            var callerMinPriority = caller
                ?.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                .Select(ar => ar.Role!.Priority)
                .DefaultIfEmpty(int.MaxValue)
                .Min();

            foreach (var gid in ids)
            {
                var grp = await repository.GetByIdWithDetailsAsync(gid, cancellationToken);
                if (grp == null)
                    continue;
                foreach (var member in grp.AdminUserGroups)
                {
                    if (member.Admin?.IsProtected == true)
                        return Error.Forbidden(localizer["authorization.forbidden"]);
                    if (callerMinPriority.HasValue)
                    {
                        var memberWithRoles = await adminRepository.GetWithRolesAsync(
                            member.AdminId,
                            cancellationToken
                        );
                        var memberBestPriority = memberWithRoles
                            ?.AdminRoles.Where(ar =>
                                ar.IsActive && !ar.IsDeleted && ar.Role != null
                            )
                            .Select(ar => ar.Role!.Priority)
                            .DefaultIfEmpty(int.MaxValue)
                            .Min();
                        if (memberBestPriority <= callerMinPriority.Value)
                            return Error.Forbidden(localizer["authorization.forbidden"]);
                    }
                }
            }
        }

        var count = await repository.BulkUpdateStatusAsync(
            ids,
            request.IsActive,
            request.CascadeAdmins,
            cancellationToken
        );
        if (count > 0)
            permissionCache?.InvalidateAll();

        return count;
    }
}

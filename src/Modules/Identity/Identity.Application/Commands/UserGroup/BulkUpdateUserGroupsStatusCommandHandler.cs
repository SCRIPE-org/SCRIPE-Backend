using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkUpdateUserGroupsStatusCommand"/> command.
/// Integrates with ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class BulkUpdateUserGroupsStatusCommandHandler(
    IUserGroupRepository repository,
    IIdEncryptionService idEncryption,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser,
    ILocalizer localizer,
    IAdminRepository? adminRepository = null,
    IAdminPermissionCache? permissionCache = null,
    IDataScopeService? dataScopeService = null
) : IRequestHandler<BulkUpdateUserGroupsStatusCommand, Result<int>>
{
    /// <summary>
    /// Handles bulk active-status updates for selected user groups.
    /// </summary>
    public async Task<Result<int>> Handle(
        BulkUpdateUserGroupsStatusCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!currentUser.HasPermissionForTenant("user_groups.update", currentUser.TenantId))
            return Error.Forbidden(localizer["authorization.forbidden"]);

        if (
            request.CascadeAdmins
            && !currentUser.IsSystemProtectedAdmin
            && !currentUser.HasPermissionForTenant("admins.update", currentUser.TenantId)
        )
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
            .Distinct()
            .ToList();

        if (decryptedIds.Count == 0)
            return 0;

        IReadOnlyList<Guid>? accessibleTenantIds =
            dataScopeService != null
                ? await dataScopeService.GetAccessibleTenantIdsAsync(
                    "user_groups.update",
                    cancellationToken
                )
                : null;

        var affectedAdminIds = new HashSet<Guid>();
        int? callerMinPriority = null;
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
            callerMinPriority = caller
                ?.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                .Select(ar => ar.Role!.Priority)
                .DefaultIfEmpty(int.MaxValue)
                .Min();
        }

        foreach (var gid in decryptedIds)
        {
            var grp = await repository.GetByIdWithDetailsAsync(gid, cancellationToken);
            if (grp == null)
                continue;
            if (!currentUser.HasPermissionForTenant("user_groups.update", grp.TenantId))
                return Error.NotFound(ErrorCodes.NotFound, localizer.NotFound("userGroup"));
            if (
                accessibleTenantIds != null
                && (!grp.TenantId.HasValue || !accessibleTenantIds.Contains(grp.TenantId.Value))
            )
                return Error.NotFound(ErrorCodes.NotFound, localizer.NotFound("userGroup"));

            foreach (var member in grp.AdminUserGroups)
            {
                affectedAdminIds.Add(member.AdminId);
                if (request.CascadeAdmins && !currentUser.IsSystemProtectedAdmin)
                {
                    if (member.Admin?.IsProtected == true)
                        return Error.Forbidden(localizer["authorization.forbidden"]);
                    if (callerMinPriority.HasValue && adminRepository != null)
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
            decryptedIds,
            request.IsActive,
            request.CascadeAdmins,
            cancellationToken
        );
        if (count > 0 && permissionCache != null)
        {
            if (affectedAdminIds.Count > 0)
            {
                foreach (var aid in affectedAdminIds)
                    permissionCache.InvalidateAdmin(aid);
            }
            else
            {
                permissionCache.InvalidateAll();
            }
        }

        return count;
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.UserGroup;
using Identity.Application.Services;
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
    IUserRepository? adminRepository = null,
    IAdminPermissionCache? permissionCache = null,
    IDataScopeService? dataScopeService = null,
    IRoleRepository? roleRepository = null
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
            && !currentUser.HasPermissionForTenant("users.update", currentUser.TenantId)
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

        if (!EncryptedIdListResolver.TryResolveAll(request.Ids, idEncryption, out var decryptedIds))
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                localizer["entity.invalidId", new { entity = localizer.Entity("userGroup") }]
            );
        }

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
        var checkedCascadeAdmins = new HashSet<Guid>();
        int? callerMinPriority = null;
        if (request.CascadeAdmins && !AccountScopePolicyHelper.IsSystemProtectedAdmin(currentUser))
        {
            callerMinPriority = await RolePriorityPolicyHelper.ResolveCallerMinPriorityAsync(
                currentUser,
                adminRepository,
                roleRepository,
                cancellationToken,
                failClosedWhenCallerMissing: true
            );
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

            if (
                !request.IsActive
                && UserGroupSelfEvasionGuard.IsSelfRestrictingGroup(grp, currentUser)
            )
                return AccountScopePolicyHelper.Forbidden(localizer);

            foreach (var member in grp.UserGroupMemberships)
                affectedAdminIds.Add(member.UserId);

            if (
                request.CascadeAdmins
                && !AccountScopePolicyHelper.IsSystemProtectedAdmin(currentUser)
            )
            {
                var cascadeCheck = await RolePriorityPolicyHelper.ValidateCascadeAdminsAsync(
                    grp.UserGroupMemberships,
                    callerMinPriority,
                    adminRepository,
                    localizer,
                    checkedCascadeAdmins,
                    cancellationToken
                );
                if (cascadeCheck.IsFailure)
                    return cascadeCheck.Error;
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

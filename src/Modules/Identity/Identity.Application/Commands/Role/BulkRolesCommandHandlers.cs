using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Executes fail-closed bulk soft-deletion of roles and updates permission caches,
/// navigation stamps, tenant quotas, and lifecycle audit logs.
/// </summary>
public sealed class BulkDeleteRolesCommandHandler(
    IRoleRepository repository,
    IFeatureChecker featureChecker,
    ICurrentUser currentUser,
    ILocalizer localizer,
    ITenantGuardianService? guardianService = null,
    IAdminRepository? adminRepository = null,
    IDataScopeService? dataScopeService = null,
    IAdminPermissionCache? permissionCache = null,
    IRoleAuditService? roleAuditService = null,
    ITenantQuotaService? quotaService = null,
    INavigationCacheStampService? navCacheStampService = null,
    IIdentityUnitOfWork? unitOfWork = null
) : IRequestHandler<BulkDeleteRolesCommand, Result<int>>
{
    /// <summary>
    /// Handles the bulk delete roles operation with fail-closed validation on all requested IDs.
    /// </summary>
    public async Task<Result<int>> Handle(
        BulkDeleteRolesCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!currentUser.HasPermissionForTenant("roles.delete", currentUser.TenantId))
            return Error.Forbidden(localizer["authorization.forbidden"]);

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
        if (request.Ids.Count == 0 || request.Ids.Any(id => id == Guid.Empty))
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                localizer["entity.invalidId", new { entity = localizer.Entity("role") }]
            );
        }

        var distinctIds = request.Ids.Distinct().ToList();
        var roles = await repository.GetByIdsAsync(distinctIds, cancellationToken);
        if (roles.Count != distinctIds.Count)
            return Error.NotFound(ErrorCodes.NotFound, localizer.NotFound("role"));

        IReadOnlyList<Guid>? accessibleTenantIds =
            dataScopeService != null
                ? await dataScopeService.GetAccessibleTenantIdsAsync(
                    "roles.delete",
                    cancellationToken
                )
                : null;

        int? callerMinPriority = null;
        if (!currentUser.IsSystemProtectedAdmin)
        {
            callerMinPriority = await RolePriorityPolicyHelper.ResolveCallerMinPriorityAsync(
                currentUser,
                adminRepository,
                repository,
                cancellationToken
            );
        }

        var deletableIds = new List<Guid>(roles.Count);
        foreach (var role in roles)
        {
            if (!currentUser.HasPermissionForTenant("roles.delete", role.TenantId))
                return Error.NotFound(ErrorCodes.NotFound, localizer.NotFound("role"));

            if (
                accessibleTenantIds != null
                && (!role.TenantId.HasValue || !accessibleTenantIds.Contains(role.TenantId.Value))
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, localizer.NotFound("role"));
            }

            if (role.IsSystem)
                return Error.Validation(
                    ErrorCodes.RoleSystemProtected,
                    localizer["role.cannotDeleteSystem"]
                );

            if (callerMinPriority.HasValue && role.Priority <= callerMinPriority.Value)
            {
                return Error.Forbidden(
                    ErrorCodes.RoleInsufficientPriority,
                    localizer[
                        "role.insufficientPriority",
                        new { priority = role.Priority, minPriority = callerMinPriority.Value }
                    ]
                );
            }

            if (guardianService != null)
            {
                var guardianResult = await guardianService.ValidateRoleDeletion(
                    role.Id,
                    cancellationToken
                );
                if (guardianResult.IsFailure)
                    return guardianResult.Error;
            }
            else if (!role.IsDeletable || role.IsTenantSuperAdmin || role.IsDefaultRole)
            {
                return Error.Forbidden(
                    "GUARDIAN_PROTECTED_ROLE",
                    localizer["role.cannotDeleteSystem"]
                );
            }

            var adminCount = await repository.CountAdminsWithRoleAsync(role.Id, cancellationToken);
            if (adminCount > 0)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    localizer["role.cannotDeleteWithAdmins", new { count = adminCount }]
                );
            }

            deletableIds.Add(role.Id);
        }

        var countResult = unitOfWork is not null
            ? await unitOfWork.ExecuteInTransactionAsync<Result<int>>(
                async ct => await repository.BulkDeleteAsync(deletableIds, ct),
                cancellationToken
            )
            : Result.Success(await repository.BulkDeleteAsync(deletableIds, cancellationToken));

        if (countResult.IsFailure)
            return countResult;

        if (countResult.Value > 0)
        {
            foreach (var role in roles)
            {
                permissionCache?.InvalidateByRole(role.Id);

                if (quotaService is not null && role.TenantId.HasValue)
                    await quotaService.OnResourceDeletedAsync(
                        role.TenantId.Value,
                        "role",
                        cancellationToken
                    );

                if (roleAuditService is not null)
                {
                    await roleAuditService.LogRoleLifecycleAsync(
                        new RoleLifecycleAuditEvent(
                            role.Id,
                            role.Code,
                            "Deleted",
                            role.TenantId,
                            role.Priority,
                            role.NameEn,
                            null,
                            currentUser.Id,
                            DateTime.UtcNow
                        ),
                        cancellationToken
                    );
                }
            }

            foreach (var tenantId in roles.Select(r => r.TenantId).Distinct())
            {
                await WorkspaceEntryPolicySecurityHelper.BumpRoleNavigationCacheAsync(
                    navCacheStampService,
                    tenantId,
                    cancellationToken
                );
            }
        }

        return countResult;
    }
}

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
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
    ILocalizer localizer,
    ITenantGuardianService? guardianService = null,
    IAdminRepository? adminRepository = null,
    IDataScopeService? dataScopeService = null,
    IAdminPermissionCache? permissionCache = null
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

        var roles = await repository.GetByIdsAsync(request.Ids, cancellationToken);
        if (roles.Count == 0)
            return 0;

        IReadOnlyList<Guid>? accessibleTenantIds =
            dataScopeService != null
                ? await dataScopeService.GetAccessibleTenantIdsAsync(
                    "roles.delete",
                    cancellationToken
                )
                : null;

        int? callerMinPriority = null;
        if (
            !currentUser.IsSystemProtectedAdmin
            && adminRepository != null
            && currentUser.Id.HasValue
        )
        {
            var now = DateTime.UtcNow;
            var caller = await adminRepository.GetWithRolesAsync(
                currentUser.Id.Value,
                cancellationToken
            );
            if (caller != null)
            {
                callerMinPriority = caller
                    .AdminRoles.Where(ar =>
                        ar.IsActive
                        && !ar.IsDeleted
                        && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                        && ar.Role != null
                        && !ar.Role.IsDeleted
                    )
                    .Select(ar => ar.Role!.Priority)
                    .DefaultIfEmpty(int.MaxValue)
                    .Min();
            }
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

            if (role.IsSystem || !role.IsDeletable)
                continue;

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

        if (deletableIds.Count == 0)
            return 0;

        var count = await repository.BulkDeleteAsync(deletableIds, cancellationToken);
        if (count > 0 && permissionCache != null)
        {
            foreach (var deletedId in deletableIds)
            {
                permissionCache.InvalidateByRole(deletedId);
            }
        }

        return count;
    }
}

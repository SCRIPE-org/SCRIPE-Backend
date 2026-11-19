using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkDeleteAllRolesCommand"/> command.
/// Integrates with localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class BulkDeleteAllRolesCommandHandler(
    IRoleRepository repository,
    ICurrentUser currentUser,
    IFeatureChecker featureChecker,
    ILocalizer localizer,
    IDataScopeService dataScopeService,
    ITenantGuardianService? guardianService = null,
    IAdminRepository? adminRepository = null,
    IAdminPermissionCache? permissionCache = null
) : IRequestHandler<BulkDeleteAllRolesCommand, Result<int>>
{
    /// <summary>
    /// Handles the bulk delete all roles operation.
    /// </summary>
    public async Task<Result<int>> Handle(
        BulkDeleteAllRolesCommand request,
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
                return Error.Validation("Invalid TenantId format.");
            tenantId = parsedTenantId;
        }

        if (!currentUser.HasPermissionForTenant("roles.delete", tenantId ?? currentUser.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, "Tenant or role not found");

        var accessibleTenantIds = await dataScopeService.GetAccessibleTenantIdsAsync(
            "roles.delete",
            cancellationToken
        );
        if (!tenantId.HasValue && accessibleTenantIds is null && currentUser.TenantId.HasValue)
            tenantId = currentUser.TenantId;

        if (
            tenantId.HasValue
            && accessibleTenantIds != null
            && !accessibleTenantIds.Contains(tenantId.Value)
        )
            return Error.NotFound(ErrorCodes.NotFound, "Tenant or role not found");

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

        var ids = new List<Guid>();
        var page = 1;
        IReadOnlyList<Identity.Domain.Entities.Role> items;
        do
        {
            (items, _) = await repository.GetPagedAsync(
                page: page,
                pageSize: 100,
                tenantId: tenantId,
                search: request.Filter.Search,
                accessibleTenantIds: tenantId.HasValue ? null : accessibleTenantIds,
                ct: cancellationToken
            );

            foreach (var r in items.Where(r => r.IsDeletable && !r.IsSystem))
            {
                if (callerMinPriority.HasValue && r.Priority <= callerMinPriority.Value)
                    continue;

                if (guardianService != null)
                {
                    var guardianResult = await guardianService.ValidateRoleDeletion(
                        r.Id,
                        cancellationToken
                    );
                    if (guardianResult.IsFailure)
                        continue;
                }

                if (await repository.CountAdminsWithRoleAsync(r.Id, cancellationToken) > 0)
                    continue;

                ids.Add(r.Id);
            }

            page++;
        } while (items.Count == 100);

        if (ids.Count == 0)
            return 0;

        var count = await repository.BulkDeleteAsync(ids, cancellationToken);
        if (count > 0 && permissionCache != null)
        {
            foreach (var deletedId in ids)
            {
                permissionCache.InvalidateByRole(deletedId);
            }
        }

        return count;
    }
}

using Core.Domain.Specifications;
using Identity.Domain.Entities;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Tenant-scoped bulk status update and soft-deletion operations for <see cref="UserRepository"/>.
/// </summary>
public partial class UserRepository
{
    /// <summary>
    /// Bulk-updates the active status and deactivation reason of operators within allowed scopes.
    /// </summary>
    public async Task<int> BulkUpdateStatusAsync(
        IEnumerable<Guid>? ids,
        bool isActive,
        bool protectTenantGuardians,
        string? search = null,
        bool? currentStatus = null,
        string? deactivationReason = null,
        string? deactivationReasonFilter = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = BuildBulkMutationQuery(ids, search, currentStatus, accessibleTenantIds);

        if (!string.IsNullOrEmpty(deactivationReasonFilter))
            query = query.Where(a => a.DeactivationReason == deactivationReasonFilter);

        if (protectTenantGuardians && !isActive)
        {
            query = ApplyTenantGuardianProtection(query);
        }

        return await query.ExecuteUpdateAsync(
            setters =>
                setters
                    .SetProperty(a => a.IsActive, isActive)
                    .SetProperty(a => a.DeactivationReason, isActive ? null : deactivationReason),
            ct
        );
    }

    /// <summary>
    /// Bulk soft-deletes non-protected operators selected by IDs or search filters within allowed scopes.
    /// </summary>
    public async Task<int> BulkDeleteAsync(
        IEnumerable<Guid>? ids,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = ApplyTenantGuardianProtection(
            BuildBulkMutationQuery(ids, search, isActive, accessibleTenantIds)
        );

        return await query.ExecuteUpdateAsync(
            setters => setters.SetProperty(a => a.IsDeleted, true),
            ct
        );
    }

    /// <summary>
    /// Applies the caller's tenant scope and rejects accounts with active role assignments outside that scope.
    /// </summary>
    internal IQueryable<global::Identity.Domain.Entities.User> ApplyBulkMutationTenantScope(
        IQueryable<global::Identity.Domain.Entities.User> query,
        IReadOnlyList<Guid>? accessibleTenantIds
    )
    {
        if (accessibleTenantIds is null)
        {
            return query;
        }

        var tenantIds = accessibleTenantIds.Distinct().ToArray();
        if (tenantIds.Length == 0)
        {
            return query.Where(_ => false);
        }

        query = query
            .IgnoreQueryFilters()
            .Where(user =>
                !user.IsDeleted
                && user.TenantId.HasValue
                && tenantIds.Contains(user.TenantId.Value)
            );

        var outOfScopeUserIds = Context
            .Set<UserRole>()
            .IgnoreQueryFilters()
            .Where(role =>
                !role.IsDeleted
                && (!role.TenantId.HasValue || !tenantIds.Contains(role.TenantId.Value))
            )
            .Select(role => role.UserId);

        return query.Where(user => !outOfScopeUserIds.Contains(user.Id));
    }

    /// <summary>
    /// Excludes protected and last tenant super-user accounts from bulk mutations.
    /// </summary>
    internal static IQueryable<global::Identity.Domain.Entities.User> ApplyTenantGuardianProtection(
        IQueryable<global::Identity.Domain.Entities.User> query
    )
    {
        return query.Where(user => !user.IsProtected && !user.IsLastSuperUserInTenant);
    }

    /// <summary>
    /// Soft-deletes all active operators belonging to any of the specified tenant identifiers.
    /// </summary>
    public async Task<int> BulkSoftDeleteByTenantIdsAsync(
        IEnumerable<Guid> tenantIds,
        Guid? deletedBy = null,
        CancellationToken ct = default
    )
    {
        var tenantIdList = tenantIds.ToList();
        if (tenantIdList.Count == 0)
            return 0;

        // Preserve guardian protection flags for un-deletion; permanent cleanup clears them.
        return await AsQueryable()
            .Where(
                new NotDeletedSpec<global::Identity.Domain.Entities.User>().And(
                    new UserByTenantScopeSpec(tenantIdList)
                )
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.IsDeleted, true)
                        .SetProperty(a => a.DeletedAt, DateTime.UtcNow)
                        .SetProperty(a => a.DeletedBy, deletedBy),
                ct
            );
    }

    private IQueryable<global::Identity.Domain.Entities.User> BuildBulkMutationQuery(
        IEnumerable<Guid>? ids,
        string? search,
        bool? statusFilter,
        IReadOnlyList<Guid>? accessibleTenantIds
    )
    {
        var query = ApplyBulkMutationTenantScope(AsQueryable(), accessibleTenantIds)
            .Where(new NotDeletedSpec<global::Identity.Domain.Entities.User>());

        if (ids != null && ids.Any())
        {
            var idList = ids.ToList();
            return query.Where(new ByIdsSpec<global::Identity.Domain.Entities.User>(idList));
        }

        if (!string.IsNullOrEmpty(search))
            query = query.Where(new UserSearchSpec(search));

        if (statusFilter.HasValue)
            query = query.Where(new UserStatusSpec(statusFilter.Value));

        return query;
    }
}

using Core.Domain.Specifications;
using Identity.Domain.Entities;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Paginated lookup queries and bulk status/deletion operations for <see cref="CustomerAccountRepository"/>.
/// </summary>
public partial class CustomerAccountRepository
{
    /// <summary>
    /// Retrieves a paginated customer account lookup list scoped to the specified hierarchy of accessible tenants.
    /// </summary>
    public async Task<(IReadOnlyList<CustomerAccount> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default,
        IReadOnlyList<string>? emailSearchAliases = null
    )
    {
        if (accessibleTenantIds is null || accessibleTenantIds.Count == 0)
        {
            return (Array.Empty<CustomerAccount>(), 0);
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = AsNoTrackingIgnoreFilters()
            .Where(customerAccount =>
                !customerAccount.IsDeleted && accessibleTenantIds.Contains(customerAccount.TenantId)
            );

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(new CustomerAccountSearchSpec(search, emailSearchAliases));
        }

        var totalCount = await query.CountAsync(ct);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<CustomerAccount>(), totalCount);
        }

        var items = await query
            .OrderByDescending(customerAccount => customerAccount.CreatedAt)
            .ThenBy(customerAccount => customerAccount.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    /// <summary>
    /// Retrieves a single customer account for cross-module lookup within the accessible tenant scope.
    /// </summary>
    public async Task<CustomerAccount?> GetLookupByIdAsync(
        Guid customerAccountId,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    )
    {
        if (accessibleTenantIds is null || accessibleTenantIds.Count == 0)
        {
            return null;
        }

        return await AsNoTrackingIgnoreFilters()
            .Where(customerAccount =>
                !customerAccount.IsDeleted && accessibleTenantIds.Contains(customerAccount.TenantId)
            )
            .FirstOrDefaultAsync(customerAccount => customerAccount.Id == customerAccountId, ct);
    }

    /// <summary>
    /// Resolves customer accounts matching any of the supplied email or username natural keys within accessible tenants.
    /// </summary>
    public async Task<IReadOnlyList<CustomerAccount>> GetLookupByNaturalKeysAsync(
        IReadOnlyList<string> naturalKeys,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    )
    {
        if (accessibleTenantIds is null || accessibleTenantIds.Count == 0 || naturalKeys.Count == 0)
        {
            return [];
        }

        var lowered = naturalKeys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

        if (lowered.Count == 0)
        {
            return [];
        }

        return await AsNoTrackingIgnoreFilters()
            .Where(customerAccount =>
                !customerAccount.IsDeleted
                && accessibleTenantIds.Contains(customerAccount.TenantId)
                && (
                    (
                        customerAccount.Email != null
                        && lowered.Contains(customerAccount.Email.ToLower())
                    ) || lowered.Contains(customerAccount.Username.ToLower())
                )
            )
            .ToListAsync(ct);
    }

    /// <summary>
    /// Bulk-updates the active status of customer accounts selected by explicit IDs or filtered criteria.
    /// </summary>
    public async Task<int> BulkUpdateStatusAsync(
        IEnumerable<Guid>? ids,
        bool isActive,
        IEnumerable<Guid>? allowedTenantIds = null,
        string? search = null,
        bool? currentStatus = null,
        CancellationToken ct = default
    )
    {
        var query = BuildBulkTargetQuery(ids, allowedTenantIds, search, currentStatus);
        var targetCustomerAccountIds = !isActive
            ? await query.Select(u => u.Id).ToListAsync(ct)
            : [];
        var count = await query.ExecuteUpdateAsync(
            setters => setters.SetProperty(u => u.IsActive, isActive),
            ct
        );

        if (count > 0 && !isActive && targetCustomerAccountIds.Count > 0)
        {
            var context = (IdentityDbContext)Context;
            var now = DateTime.UtcNow;
            await context
                .RefreshTokens.Where(rt =>
                    rt.CustomerAccountId.HasValue
                    && targetCustomerAccountIds.Contains(rt.CustomerAccountId.Value)
                    && rt.RevokedAt == null
                )
                .ExecuteUpdateAsync(
                    setters =>
                        setters
                            .SetProperty(rt => rt.RevokedAt, now)
                            .SetProperty(
                                rt => rt.RevokedReason,
                                "Customer account bulk deactivated"
                            ),
                    ct
                );
        }

        return count;
    }

    /// <summary>
    /// Bulk soft-deletes customer accounts selected by explicit IDs or filtered criteria.
    /// </summary>
    public async Task<int> BulkDeleteAsync(
        IEnumerable<Guid>? ids,
        IEnumerable<Guid>? allowedTenantIds = null,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
    )
    {
        var query = BuildBulkTargetQuery(ids, allowedTenantIds, search, isActive);
        var targetCustomerAccountIds = await query.Select(u => u.Id).ToListAsync(ct);
        if (targetCustomerAccountIds.Count == 0)
            return 0;

        var now = DateTime.UtcNow;
        var count = await query.ExecuteUpdateAsync(
            setters =>
                setters
                    .SetProperty(u => u.IsDeleted, true)
                    .SetProperty(u => u.IsActive, false)
                    .SetProperty(u => u.DeletedAt, now),
            ct
        );

        if (count > 0)
        {
            var context = (IdentityDbContext)Context;
            await context
                .RefreshTokens.Where(rt =>
                    rt.CustomerAccountId.HasValue
                    && targetCustomerAccountIds.Contains(rt.CustomerAccountId.Value)
                    && rt.RevokedAt == null
                )
                .ExecuteUpdateAsync(
                    setters =>
                        setters
                            .SetProperty(rt => rt.RevokedAt, now)
                            .SetProperty(rt => rt.RevokedReason, "Customer account bulk deleted"),
                    ct
                );
        }

        return count;
    }

    /// <summary>
    /// Bulk soft-deletes all active customer accounts belonging to any of the specified tenant identifiers.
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

        return await AsQueryable()
            .Where(
                new NotDeletedSpec<CustomerAccount>().And(
                    new CustomerAccountByTenantScopeSpec(tenantIdList)
                )
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.IsDeleted, true)
                        .SetProperty(u => u.DeletedAt, DateTime.UtcNow)
                        .SetProperty(u => u.DeletedBy, deletedBy),
                ct
            );
    }

    private IQueryable<CustomerAccount> BuildBulkTargetQuery(
        IEnumerable<Guid>? ids,
        IEnumerable<Guid>? allowedTenantIds,
        string? search,
        bool? statusFilter
    )
    {
        var query = AsQueryable().Where(new NotDeletedSpec<CustomerAccount>());

        if (allowedTenantIds != null)
        {
            var allowedSet = allowedTenantIds.ToList();
            if (allowedSet.Count == 0)
                return query.Where(_ => false);
            query = query.Where(new CustomerAccountByTenantScopeSpec(allowedSet));
        }

        if (ids != null)
        {
            var idList = ids.Distinct().ToList();
            if (idList.Count == 0)
                return query.Where(_ => false);
            query = query.Where(new ByIdsSpec<CustomerAccount>(idList));
        }
        else
        {
            if (!string.IsNullOrEmpty(search))
                query = query.Where(new CustomerAccountSearchSpec(search));

            if (statusFilter.HasValue)
                query = query.Where(new CustomerAccountStatusSpec(statusFilter.Value));
        }

        return query;
    }
}

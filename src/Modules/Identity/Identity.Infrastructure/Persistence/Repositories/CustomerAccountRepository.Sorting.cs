using Identity.Domain.Entities;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Server-sorted paginated customer account queries for <see cref="CustomerAccountRepository"/>.
/// </summary>
public partial class CustomerAccountRepository
{
    /// <summary>
    /// Retrieves a paginated list of customer accounts filtered by search text, active status, and tenant scope.
    /// </summary>
    public Task<(IReadOnlyList<CustomerAccount> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            search,
            isActive,
            accessibleTenantIds,
            sortBy: null,
            sortDirection: null,
            ct
        );

    /// <summary>
    /// Retrieves a paginated, server-sorted list of customer accounts filtered by search text, active status, and tenant scope.
    /// </summary>
    public async Task<(IReadOnlyList<CustomerAccount> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        IReadOnlyList<Guid>? accessibleTenantIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = AsNoTracking();

        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
            {
                return (Array.Empty<CustomerAccount>(), 0);
            }

            query = query.Where(new CustomerAccountByTenantScopeSpec(accessibleTenantIds));
        }

        if (!string.IsNullOrEmpty(search))
            query = query.Where(new CustomerAccountSearchSpec(search));

        if (isActive.HasValue)
            query = query.Where(new CustomerAccountStatusSpec(isActive.Value));

        var totalCount = await query.CountAsync(ct);

        var items = await ApplySort(query, sortBy, sortDirection)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    private static IOrderedQueryable<CustomerAccount> ApplySort(
        IQueryable<CustomerAccount> query,
        string? sortBy,
        string? sortDirection
    )
    {
        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );

        return (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "username" => descending
                ? query.OrderByDescending(u => u.Username).ThenBy(u => u.Id)
                : query.OrderBy(u => u.Username).ThenBy(u => u.Id),
            "firstname" => descending
                ? query.OrderByDescending(u => u.FirstName).ThenBy(u => u.Id)
                : query.OrderBy(u => u.FirstName).ThenBy(u => u.Id),
            "lastname" => descending
                ? query.OrderByDescending(u => u.LastName).ThenBy(u => u.Id)
                : query.OrderBy(u => u.LastName).ThenBy(u => u.Id),
            "name" or "fullname" => descending
                ? query
                    .OrderByDescending(u => u.FirstName)
                    .ThenByDescending(u => u.LastName)
                    .ThenBy(u => u.Id)
                : query.OrderBy(u => u.FirstName).ThenBy(u => u.LastName).ThenBy(u => u.Id),
            "email" => descending
                ? query.OrderByDescending(u => u.Email).ThenBy(u => u.Id)
                : query.OrderBy(u => u.Email).ThenBy(u => u.Id),
            "isactive" or "status" => descending
                ? query.OrderByDescending(u => u.IsActive).ThenBy(u => u.Id)
                : query.OrderBy(u => u.IsActive).ThenBy(u => u.Id),
            "lastloginat" => descending
                ? query.OrderByDescending(u => u.LastLoginAt).ThenBy(u => u.Id)
                : query.OrderBy(u => u.LastLoginAt).ThenBy(u => u.Id),
            "createdat" => descending
                ? query.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
                : query.OrderBy(u => u.CreatedAt).ThenBy(u => u.Id),
            _ => query.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id),
        };
    }
}

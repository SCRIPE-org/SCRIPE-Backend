using Core.Domain.Specifications;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Repositories;

/// <summary>
/// Operational branch-scoped list and lookup queries for <see cref="TeamRepository"/>.
/// </summary>
public partial class TeamRepository
{
    public async Task<IReadOnlyList<Guid>?> GetDistinctBranchIdsAsync(
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(new NotDeletedSpec<Team>())
            .Select(t => t.DepartmentNavigation.BranchId)
            .Distinct()
            .ToListAsync(ct);

    public Task<(IReadOnlyList<Team> Items, int TotalCount)> GetPagedByBranchesAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> allowedBranchIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            sortBy,
            sortDirection,
            tenantIds: null,
            includePlatformRows: true,
            ct,
            allowedBranchIds
        );

    public async Task<
        IReadOnlyList<(Guid TenantId, Guid BranchId)>
    > GetLookupDistinctBranchPairsAsync(
        IReadOnlyList<Guid> tenantIds,
        CancellationToken ct = default
    )
    {
        if (tenantIds.Count == 0)
        {
            return [];
        }

        var rows = await Context
            .Set<Team>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => !t.IsDeleted && t.TenantId.HasValue && tenantIds.Contains(t.TenantId.Value))
            .Select(t => new { TenantId = t.TenantId!.Value, t.DepartmentNavigation.BranchId })
            .Distinct()
            .ToListAsync(ct);

        return rows.Select(r => (r.TenantId, r.BranchId)).ToList();
    }

    public Task<(IReadOnlyList<Team> Items, int TotalCount)> GetLookupPagedOperationalScopedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> tenantWideIds,
        IReadOnlyCollection<Guid> restrictedTenantIds,
        IReadOnlyCollection<Guid> allowedBranchIds,
        bool includePlatformRows,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            sortBy: null,
            sortDirection: null,
            tenantIds: null,
            includePlatformRows,
            ct,
            allowedBranchIds,
            tenantWideIds,
            restrictedTenantIds
        );
}

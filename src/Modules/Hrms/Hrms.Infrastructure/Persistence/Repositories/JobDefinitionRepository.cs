using Core.Application.Common;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class JobDefinitionRepository : Repository<JobDefinition, Guid>, IJobDefinitionRepository
{
    public JobDefinitionRepository(HrmsDbContext context)
        : base(context) { }

    public Task<(IReadOnlyList<JobDefinition> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
    ) =>
        GetPagedSortedAsync(
            page,
            pageSize,
            search,
            isActive,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public async Task<(IReadOnlyList<JobDefinition> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var query = AsNoTracking().Where(new NotDeletedSpec<JobDefinition>());

        if (isActive.HasValue)
        {
            query = query.Where(j => j.IsActive == isActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(j => j.Code.ToLower().Contains(s) || j.Title.ToLower().Contains(s));
        }

        var totalCount = await query.CountAsync(ct);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<JobDefinition>(), totalCount);
        }

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<JobDefinition> ordered = SortCriteriaHelper.NormalizeKey(sortBy) switch
        {
            "code" => descending
                ? query.OrderByDescending(j => j.Code)
                : query.OrderBy(j => j.Code),
            "title" => descending
                ? query.OrderByDescending(j => j.Title)
                : query.OrderBy(j => j.Title),
            "isactive" => descending
                ? query.OrderByDescending(j => j.IsActive)
                : query.OrderBy(j => j.IsActive),
            "createdat" => descending
                ? query.OrderByDescending(j => j.CreatedAt)
                : query.OrderBy(j => j.CreatedAt),
            _ => query.OrderBy(j => j.Code),
        };

        var items = await ordered
            .ThenBy(j => j.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public Task<JobDefinition?> GetByCodeAsync(
        string code,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return Context
            .Set<JobDefinition>()
            .AsNoTracking()
            .Where(j =>
                j.TenantId == tenantId && j.Code.ToLower() == code.ToLower() && !j.IsDeleted
            )
            .FirstOrDefaultAsync(ct);
    }
}

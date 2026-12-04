using Core.Application.Common;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class ShiftTemplateRepository : Repository<ShiftTemplate, Guid>, IShiftTemplateRepository
{
    public ShiftTemplateRepository(HrmsDbContext context)
        : base(context) { }

    public Task<(IReadOnlyList<ShiftTemplate> Items, int TotalCount)> GetPagedAsync(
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

    public async Task<(IReadOnlyList<ShiftTemplate> Items, int TotalCount)> GetPagedSortedAsync(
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

        var query = AsNoTracking().Where(new NotDeletedSpec<ShiftTemplate>());

        if (isActive.HasValue)
        {
            query = query.Where(s => s.IsActive == isActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(x => x.Code.ToLower().Contains(s) || x.Name.ToLower().Contains(s));
        }

        var totalCount = await query.CountAsync(ct);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<ShiftTemplate>(), totalCount);
        }

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<ShiftTemplate> ordered = SortCriteriaHelper.NormalizeKey(sortBy) switch
        {
            "code" => descending
                ? query.OrderByDescending(s => s.Code)
                : query.OrderBy(s => s.Code),
            "name" => descending
                ? query.OrderByDescending(s => s.Name)
                : query.OrderBy(s => s.Name),
            "starttime" => descending
                ? query.OrderByDescending(s => s.StartTime)
                : query.OrderBy(s => s.StartTime),
            "endtime" => descending
                ? query.OrderByDescending(s => s.EndTime)
                : query.OrderBy(s => s.EndTime),
            "durationhours" => descending
                ? query.OrderByDescending(s => s.DurationHours)
                : query.OrderBy(s => s.DurationHours),
            "breakminutes" => descending
                ? query.OrderByDescending(s => s.BreakMinutes)
                : query.OrderBy(s => s.BreakMinutes),
            "isovernight" => descending
                ? query.OrderByDescending(s => s.IsOvernight)
                : query.OrderBy(s => s.IsOvernight),
            "isactive" => descending
                ? query.OrderByDescending(s => s.IsActive)
                : query.OrderBy(s => s.IsActive),
            "createdat" => descending
                ? query.OrderByDescending(s => s.CreatedAt)
                : query.OrderBy(s => s.CreatedAt),
            _ => query.OrderBy(s => s.Code),
        };

        var items = await ordered
            .ThenBy(s => s.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public Task<ShiftTemplate?> GetByCodeAsync(
        string code,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return Context
            .Set<ShiftTemplate>()
            .AsNoTracking()
            .Where(s =>
                s.TenantId == tenantId && s.Code.ToLower() == code.ToLower() && !s.IsDeleted
            )
            .FirstOrDefaultAsync(ct);
    }
}

using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class CompensationComponentRepository
    : Repository<CompensationComponent, Guid>,
        ICompensationComponentRepository
{
    public CompensationComponentRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<CompensationComponent>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CompensationComponentCategory? category = null,
        bool activeOnly = false,
        CancellationToken ct = default
    )
    {
        var query = Context
            .Set<CompensationComponent>()
            .AsNoTracking()
            .Where(c => c.StaffMemberId == staffMemberId);

        if (category.HasValue)
        {
            query = query.Where(c => c.Category == category.Value);
        }

        if (activeOnly)
        {
            query = query.Where(c => c.Status == CompensationComponentStatus.Active);
        }

        return await query
            .OrderByDescending(c => c.EffectiveFrom)
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CompensationComponent>> GetActiveOnDateAsync(
        Guid staffMemberId,
        DateOnly date,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<CompensationComponent>()
            .AsNoTracking()
            .Where(c =>
                c.StaffMemberId == staffMemberId
                && c.Status == CompensationComponentStatus.Active
                && c.EffectiveFrom <= date
                && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= date)
            )
            .OrderBy(c => c.Category)
            .ThenBy(c => c.Title)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CompensationComponent>> GetByStaffIdsAsync(
        IEnumerable<Guid> staffMemberIds,
        DateOnly asOfDate,
        CancellationToken ct = default
    )
    {
        var idList = staffMemberIds.ToList();
        if (idList.Count == 0)
        {
            return Array.Empty<CompensationComponent>();
        }

        return await Context
            .Set<CompensationComponent>()
            .AsNoTracking()
            .Where(c =>
                idList.Contains(c.StaffMemberId)
                && c.Status == CompensationComponentStatus.Active
                && c.EffectiveFrom <= asOfDate
                && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= asOfDate)
            )
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CompensationComponent>> GetForPeriodAsync(
        IEnumerable<Guid> staffMemberIds,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken ct = default
    )
    {
        var idList = staffMemberIds.ToList();
        if (idList.Count == 0)
        {
            return Array.Empty<CompensationComponent>();
        }

        return await Context
            .Set<CompensationComponent>()
            .AsNoTracking()
            .Where(c =>
                idList.Contains(c.StaffMemberId)
                && c.Status == CompensationComponentStatus.Active
                && c.EffectiveFrom <= periodEnd
                && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= periodStart)
            )
            .ToListAsync(ct);
    }
}

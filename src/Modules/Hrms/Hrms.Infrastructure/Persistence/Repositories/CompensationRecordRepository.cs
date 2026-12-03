using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class CompensationRecordRepository
    : Repository<CompensationRecord, Guid>,
        ICompensationRecordRepository
{
    public CompensationRecordRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<CompensationRecord>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<CompensationRecord>()
            .AsNoTracking()
            .Include(c => c.SourceContract)
            .Where(c => c.StaffMemberId == staffMemberId)
            .OrderByDescending(c => c.EffectiveFrom)
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<CompensationRecord?> GetActiveRateOnDateAsync(
        Guid staffMemberId,
        DateOnly date,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<CompensationRecord>()
            .AsNoTracking()
            .Include(c => c.SourceContract)
            .Where(c =>
                c.StaffMemberId == staffMemberId
                && c.IsActive
                && c.EffectiveFrom <= date
                && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= date)
            )
            .OrderByDescending(c => c.EffectiveFrom)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<CompensationRecord?> GetLatestByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<CompensationRecord>()
            .AsNoTracking()
            .Include(c => c.SourceContract)
            .Where(c => c.StaffMemberId == staffMemberId && c.IsActive)
            .OrderByDescending(c => c.EffectiveFrom)
            .ThenByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<bool> HasOverlappingRateAsync(
        Guid staffMemberId,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        var query = Context
            .Set<CompensationRecord>()
            .AsNoTracking()
            .Where(c => c.StaffMemberId == staffMemberId && c.IsActive);

        if (excludeId.HasValue)
        {
            query = query.Where(c => c.Id != excludeId.Value);
        }

        // Two intervals [A_start, A_end] and [B_start, B_end] overlap if:
        // A_start <= B_end AND A_end >= B_start
        // Where null end date means infinity.
        query = query.Where(c =>
            (!effectiveTo.HasValue || c.EffectiveFrom <= effectiveTo.Value)
            && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= effectiveFrom)
        );

        return await query.AnyAsync(ct);
    }

    public async Task<IReadOnlyList<CompensationRecord>> GetRatesByStaffIdsAsync(
        IEnumerable<Guid> staffMemberIds,
        DateOnly asOfDate,
        CancellationToken ct = default
    )
    {
        var idList = staffMemberIds.ToList();
        if (idList.Count == 0)
        {
            return Array.Empty<CompensationRecord>();
        }

        return await Context
            .Set<CompensationRecord>()
            .AsNoTracking()
            .Where(c =>
                idList.Contains(c.StaffMemberId)
                && c.IsActive
                && c.EffectiveFrom <= asOfDate
                && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= asOfDate)
            )
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CompensationRecord>> GetRatesForPeriodAsync(
        IEnumerable<Guid> staffMemberIds,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken ct = default
    )
    {
        var idList = staffMemberIds.ToList();
        if (idList.Count == 0)
        {
            return Array.Empty<CompensationRecord>();
        }

        return await Context
            .Set<CompensationRecord>()
            .AsNoTracking()
            .Where(c =>
                idList.Contains(c.StaffMemberId)
                && c.IsActive
                && c.EffectiveFrom <= periodEnd
                && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= periodStart)
            )
            .ToListAsync(ct);
    }
}

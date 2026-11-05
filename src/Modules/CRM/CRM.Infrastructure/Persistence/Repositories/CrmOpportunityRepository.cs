using System.Linq.Expressions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ICrmOpportunityRepository.
/// </summary>
public class CrmOpportunityRepository : Repository<CrmOpportunity, Guid>, ICrmOpportunityRepository
{
    private readonly CRMDbContext _context;

    public CrmOpportunityRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<(IReadOnlyList<CrmOpportunity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmOpportunity, bool>>? visibilityFilter = null,
        string? search = null,
        OpportunityStatus? status = null,
        string? stageKey = null,
        string? currencyCode = null,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;
        if (pageSize > 100) pageSize = 100;

        var query = AsNoTracking()
            .Where(new NotDeletedSpec<CrmOpportunity>());

        if (visibilityFilter != null)
        {
            query = query.Where(visibilityFilter);
        }

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(stageKey))
        {
            query = query.Where(x => x.StageKey == stageKey);
        }

        if (!string.IsNullOrWhiteSpace(currencyCode))
        {
            query = query.Where(x => x.CurrencyCode == currencyCode);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(x =>
                x.Title.ToLower().Contains(term) ||
                (x.StageLabelEnSnapshot != null && x.StageLabelEnSnapshot.ToLower().Contains(term)) ||
                (x.CompetitorName != null && x.CompetitorName.ToLower().Contains(term)));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<CrmOpportunity?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Opportunities
            .Where(new NotDeletedSpec<CrmOpportunity>())
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<IReadOnlyList<CrmOpportunityStageHistory>> GetStageHistoryAsync(Guid opportunityId, CancellationToken ct = default)
    {
        return await _context.OpportunityStageHistory
            .AsNoTracking()
            .Where(x => x.OpportunityId == opportunityId)
            .OrderByDescending(x => x.OccurredAtUtc)
            .Take(100)
            .ToListAsync(ct);
    }

    public void AddStageHistory(CrmOpportunityStageHistory history)
    {
        _context.OpportunityStageHistory.Add(history);
    }

    public async Task<IReadOnlyList<CrmOpportunity>> GetOpenWithoutPartyAsync(CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(new NotDeletedSpec<CrmOpportunity>())
            .Where(x => x.Status == OpportunityStatus.Open && x.PartyId == null)
            .Take(100)
            .ToListAsync(ct);
    }
}

using System.Linq.Expressions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ICrmOpportunityRepository.
/// </summary>
public partial class CrmOpportunityRepository
    : Repository<CrmOpportunity, Guid>,
        ICrmOpportunityRepository
{
    private readonly CRMDbContext _context;

    public CrmOpportunityRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    public Task<(IReadOnlyList<CrmOpportunity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmOpportunity, bool>>? visibilityFilter = null,
        string? search = null,
        OpportunityStatus? status = null,
        string? stageKey = null,
        string? currencyCode = null,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            status,
            stageKey,
            currencyCode,
            null,
            null,
            ct
        );

    public async Task<(IReadOnlyList<CrmOpportunity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmOpportunity, bool>>? visibilityFilter,
        string? search,
        OpportunityStatus? status,
        string? stageKey,
        string? currencyCode,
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

        var query = AsNoTracking().Where(new NotDeletedSpec<CrmOpportunity>());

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
                x.Title.ToLower().Contains(term)
                || (
                    x.StageLabelEnSnapshot != null
                    && x.StageLabelEnSnapshot.ToLower().Contains(term)
                )
                || (x.CompetitorName != null && x.CompetitorName.ToLower().Contains(term))
            );
        }

        var totalCount = await query.CountAsync(ct);

        var normalizedSortBy = CrmSortDirectionHelper.NormalizeKey(sortBy);
        var descending = CrmSortDirectionHelper.IsDescending(sortDirection);

        if (string.Equals(normalizedSortBy, "probability", StringComparison.Ordinal))
        {
            var joinedQuery =
                from o in query
                join s in _context.PipelineStages.AsNoTracking()
                    on o.StageId equals s.Id
                    into stages
                from stage in stages.DefaultIfEmpty()
                select new
                {
                    Opportunity = o,
                    Probability = stage != null
                        ? (stage.ProbabilityPercent ?? 0)
                        : (o.Status == OpportunityStatus.Won ? 100 : 0),
                };

            var orderedJoined = descending
                ? joinedQuery.OrderByDescending(x => x.Probability).ThenBy(x => x.Opportunity.Id)
                : joinedQuery.OrderBy(x => x.Probability).ThenBy(x => x.Opportunity.Id);

            var joinedItems = await orderedJoined
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => x.Opportunity)
                .ToListAsync(ct);

            return (joinedItems, totalCount);
        }

        query = normalizedSortBy switch
        {
            "title" => descending
                ? query.OrderByDescending(x => x.Title).ThenBy(x => x.Id)
                : query.OrderBy(x => x.Title).ThenBy(x => x.Id),
            "stagekey" => descending
                ? query.OrderByDescending(x => x.StageKey).ThenBy(x => x.Id)
                : query.OrderBy(x => x.StageKey).ThenBy(x => x.Id),
            "status" => descending
                ? query.OrderByDescending(x => x.Status).ThenBy(x => x.Id)
                : query.OrderBy(x => x.Status).ThenBy(x => x.Id),
            "estimatedamount" => descending
                ? query.OrderByDescending(x => x.EstimatedAmount).ThenBy(x => x.Id)
                : query.OrderBy(x => x.EstimatedAmount).ThenBy(x => x.Id),
            "targetclosedate" => descending
                ? query.OrderByDescending(x => x.TargetCloseDate).ThenBy(x => x.Id)
                : query.OrderBy(x => x.TargetCloseDate).ThenBy(x => x.Id),
            "createdat" => descending
                ? query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
                : query.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id),
        };

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<CrmOpportunity?> GetByIdWithTrackingAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await _context
            .Opportunities.Where(new NotDeletedSpec<CrmOpportunity>())
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<IReadOnlyList<CrmOpportunityStageHistory>> GetStageHistoryAsync(
        Guid opportunityId,
        CancellationToken ct = default
    )
    {
        return await _context
            .OpportunityStageHistory.AsNoTracking()
            .Where(x => x.OpportunityId == opportunityId)
            .OrderByDescending(x => x.OccurredAtUtc)
            .Take(100)
            .ToListAsync(ct);
    }

    public void AddStageHistory(CrmOpportunityStageHistory history)
    {
        _context.OpportunityStageHistory.Add(history);
    }

    public async Task<IReadOnlyList<CrmOpportunity>> GetOpenWithoutContactAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new NotDeletedSpec<CrmOpportunity>())
            .Where(x => x.Status == OpportunityStatus.Open && x.CanonicalContactId == null)
            .Take(100)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CrmDealContactRole>> GetContactRolesAsync(
        Guid opportunityId,
        CancellationToken ct = default
    )
    {
        return await _context
            .DealContactRoles.AsNoTracking()
            .Where(new NotDeletedSpec<CrmDealContactRole>())
            .Where(x => x.OpportunityId == opportunityId)
            .OrderByDescending(x => x.IsPrimary)
            .ThenBy(x => x.CreatedAt)
            .Take(50)
            .ToListAsync(ct);
    }

    public Task<CrmDealContactRole> AddContactRoleAsync(
        CrmDealContactRole role,
        CancellationToken ct = default
    )
    {
        _context.DealContactRoles.Add(role);
        return Task.FromResult(role);
    }

    public async Task<bool> RemoveContactRoleAsync(
        Guid opportunityId,
        Guid roleId,
        CancellationToken ct = default
    )
    {
        var existing = await _context
            .DealContactRoles.Where(new NotDeletedSpec<CrmDealContactRole>())
            .FirstOrDefaultAsync(x => x.OpportunityId == opportunityId && x.Id == roleId, ct);

        if (existing is null)
        {
            return false;
        }

        existing.IsDeleted = true;
        existing.DeletedAt = DateTime.UtcNow;
        return true;
    }

    public async Task<IReadOnlyList<CrmDealContactRole>> GetContactRolesByOpportunityIdsAsync(
        IReadOnlyCollection<Guid> opportunityIds,
        CancellationToken ct = default
    )
    {
        if (opportunityIds.Count == 0)
        {
            return Array.Empty<CrmDealContactRole>();
        }

        var distinctIds = opportunityIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return Array.Empty<CrmDealContactRole>();
        }

        var roles = new List<CrmDealContactRole>();
        foreach (var batch in distinctIds.Chunk(500))
        {
            var chunkRows = await _context
                .DealContactRoles.AsNoTracking()
                .Where(r => !r.IsDeleted && batch.Contains(r.OpportunityId))
                .ToListAsync(ct);
            roles.AddRange(chunkRows);
        }

        return roles.OrderByDescending(r => r.IsPrimary).ThenBy(r => r.CreatedAt).ToList();
    }

    public async Task<CrmDealContactRole?> FindContactRoleIncludingDeletedAsync(
        Guid tenantId,
        Guid opportunityId,
        Guid canonicalContactId,
        CancellationToken ct = default
    )
    {
        return await _context
            .DealContactRoles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                r =>
                    r.TenantId == tenantId
                    && r.OpportunityId == opportunityId
                    && r.CanonicalContactId == canonicalContactId,
                ct
            );
    }

    public async Task ClearPrimaryContactFlagAsync(
        Guid opportunityId,
        Guid excludeRoleId,
        CancellationToken ct = default
    )
    {
        var others = await _context
            .DealContactRoles.Where(r =>
                !r.IsDeleted
                && r.OpportunityId == opportunityId
                && r.Id != excludeRoleId
                && r.IsPrimary
            )
            .ToListAsync(ct);

        foreach (var item in others)
        {
            item.IsPrimary = false;
            item.ModifiedAt = DateTime.UtcNow;
        }
    }
}

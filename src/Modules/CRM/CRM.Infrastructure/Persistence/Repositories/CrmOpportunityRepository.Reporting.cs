using System.Linq.Expressions;
using Core.Domain.Specifications;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// SQL-aggregated reporting and chunked account-counting queries for <see cref="CrmOpportunityRepository"/>.
/// </summary>
public partial class CrmOpportunityRepository
{
    public async Task<IReadOnlyDictionary<Guid, int>> CountByAccountIdsAsync(
        IReadOnlyCollection<Guid> accountIds,
        Expression<Func<CrmOpportunity, bool>>? visibilityFilter = null,
        CancellationToken ct = default
    )
    {
        var distinctIds = accountIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var result = new Dictionary<Guid, int>();
        foreach (var batch in distinctIds.Chunk(500))
        {
            var query = _context
                .Opportunities.AsNoTracking()
                .Where(new NotDeletedSpec<CrmOpportunity>())
                .Where(o => o.AccountId.HasValue && batch.Contains(o.AccountId.Value));

            if (visibilityFilter != null)
            {
                query = query.Where(visibilityFilter);
            }

            var rows = await query
                .GroupBy(o => o.AccountId!.Value)
                .Select(g => new { AccountId = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            foreach (var row in rows)
            {
                result[row.AccountId] = row.Count;
            }
        }

        return result;
    }

    public async Task<CrmOpportunityReportAggregate?> GetScopedReportAggregateAsync(
        Expression<Func<CrmOpportunity, bool>> visibilityFilter,
        CancellationToken ct = default
    )
    {
        var baseQuery = _context
            .Opportunities.AsNoTracking()
            .Where(new NotDeletedSpec<CrmOpportunity>())
            .Where(visibilityFilter);

        var grouped = await baseQuery
            .GroupBy(o => new
            {
                o.CurrencyCode,
                o.Status,
                o.StageKey,
            })
            .Select(g => new
            {
                CurrencyCode = g.Key.CurrencyCode,
                Status = g.Key.Status,
                StageKey = g.Key.StageKey,
                DealCount = g.Count(),
                TotalAmount = g.Sum(x => x.EstimatedAmount),
            })
            .ToListAsync(ct);

        var stageBuckets = grouped
            .Select(g => new CrmOpportunityStageAggregate(
                string.IsNullOrWhiteSpace(g.CurrencyCode)
                    ? "SAR"
                    : g.CurrencyCode.Trim().ToUpperInvariant(),
                g.Status,
                g.StageKey,
                g.DealCount,
                g.TotalAmount
            ))
            .ToList();

        var wonCount = grouped.Where(g => g.Status == OpportunityStatus.Won).Sum(g => g.DealCount);
        var lostCount = grouped
            .Where(g => g.Status == OpportunityStatus.Lost)
            .Sum(g => g.DealCount);

        var closedDates = await baseQuery
            .Where(o =>
                (o.Status == OpportunityStatus.Won || o.Status == OpportunityStatus.Lost)
                && o.ClosedAtUtc.HasValue
            )
            .Select(o => new { o.CreatedAt, ClosedAtUtc = o.ClosedAtUtc!.Value })
            .ToListAsync(ct);

        var avgCycleDays =
            closedDates.Count > 0
                ? Math.Round(
                    (decimal)
                        closedDates.Average(x =>
                            Math.Max(1.0, (x.ClosedAtUtc - x.CreatedAt).TotalDays)
                        ),
                    1
                )
                : 0m;

        return new CrmOpportunityReportAggregate(
            stageBuckets,
            wonCount + lostCount,
            wonCount,
            lostCount,
            avgCycleDays
        );
    }
}

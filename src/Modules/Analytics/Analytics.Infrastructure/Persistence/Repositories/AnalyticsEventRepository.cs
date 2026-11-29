using Analytics.Domain.Entities;
using Analytics.Domain.Interfaces;
using Analytics.Infrastructure.Persistence;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Analytics.Infrastructure.Persistence.Repositories;

/// <summary>
/// Append-only event repository. Queries run under the AnalyticsDbContext global
/// tenant filter, so results are scoped to the active tenant automatically.
/// </summary>
public class AnalyticsEventRepository : Repository<AnalyticsEvent, Guid>, IAnalyticsEventRepository
{
    public AnalyticsEventRepository(AnalyticsDbContext context)
        : base(context) { }

    public async Task<AnalyticsEvent?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    )
    {
        // Tenant filter is applied by the DbContext; a null/empty key never matches.
        if (string.IsNullOrEmpty(idempotencyKey))
            return null;

        return await AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdempotencyKey == idempotencyKey, ct);
    }

    public async Task<(IReadOnlyList<AnalyticsEvent> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? eventName = null,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking();

        if (!string.IsNullOrEmpty(eventName))
        {
            query = query.Where(e => e.EventName == eventName);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.OccurredAt)
            .ThenByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}

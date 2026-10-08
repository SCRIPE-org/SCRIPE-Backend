using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Specifications;
using Core.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Communication.Infrastructure.Persistence;

namespace Communication.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the SentEmailLogRepository type.
/// </summary>
public sealed class SentEmailLogRepository : ISentEmailLogRepository
{
    private readonly CommunicationDbContext _db;

    public SentEmailLogRepository(CommunicationDbContext db) => _db = db;

    public async Task AddAsync(SentEmailLog log, CancellationToken ct = default) =>
        await _db.SentEmailLogs.AddAsync(log, ct);

    public async Task<(IReadOnlyList<SentEmailLog> Items, int Total)> GetAllAsync(
        int page,
        int pageSize,
        string? search = null,
        string? status = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken ct = default
    )
    {
        // Tenant global filter is deliberately left ON here: this feeds the admin-facing
        // GetSentEmailsQueryHandler, where rows carry recipient addresses and full HTML bodies.
        // Bypassing it would expose every tenant's email to any admin with emails.view.
        // Background callers that legitimately need a cross-tenant sweep must not reuse this
        // method â€” they need their own filter-bypassing query (see GetPendingEmailsDueAsync).
        var query = _db.SentEmailLogs.AsNoTracking().Where(new NotDeletedSpec<SentEmailLog>());

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(l =>
                l.To.ToLower().Contains(term) || l.Subject.ToLower().Contains(term)
            );
        }

        if (
            !string.IsNullOrWhiteSpace(status)
            && Enum.TryParse<EmailDeliveryStatus>(status, true, out var statusEnum)
        )
        {
            query = query.Where(l => l.Status == statusEnum);
        }

        if (fromDate.HasValue)
            query = query.Where(l => l.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(l => l.CreatedAt <= toDate.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public Task UpdateAsync(SentEmailLog log, CancellationToken ct = default)
    {
        _db.SentEmailLogs.Update(log);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);

    public async Task<SentEmailLog?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await _db.SentEmailLogs.FirstOrDefaultAsync(l => l.Id == id && !l.IsDeleted, ct);

    public Task DeleteAsync(SentEmailLog log, CancellationToken ct = default)
    {
        log.IsDeleted = true;
        _db.SentEmailLogs.Update(log);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<SentEmailLog>> GetPendingEmailsDueAsync(
        DateTime now,
        int batchSize,
        CancellationToken ct = default
    )
    {
        // IgnoreQueryFilters: the sole caller (EmailJobProcessor) runs in a background DI scope
        // with no HttpContext, so ICurrentUser.TenantId â€” and therefore BaseDbContext's tenant
        // global filter â€” always resolves to null. Without bypassing the filter this returns only
        // rows where TenantId IS NULL, leaving every tenant-queued email Pending forever.
        // Draining the scheduled-send queue is a system-level sweep across all tenants by design;
        // each row carries its own TenantId and must be sent from its own values, never ambient ones.
        return await _db
            .SentEmailLogs.IgnoreQueryFilters()
            .Where(l =>
                !l.IsDeleted && l.Status == EmailDeliveryStatus.Pending && l.ScheduledAt <= now
            )
            .OrderBy(l => l.ScheduledAt)
            .Take(batchSize)
            .ToListAsync(ct);
    }

    public async Task<Dictionary<string, int>> GetStatisticsAsync(CancellationToken ct = default)
    {
        var allLogs = _db.SentEmailLogs.Where(l => !l.IsDeleted);

        var now = DateTime.UtcNow;
        var todayStart = now.Date;
        var weekStart = now.Date.AddDays(-(int)now.DayOfWeek);
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var statusCounts = await allLogs
            .GroupBy(l => l.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var result = new Dictionary<string, int>
        {
            ["Sent"] =
                statusCounts.FirstOrDefault(s => s.Status == EmailDeliveryStatus.Sent)?.Count ?? 0,
            ["Failed"] =
                statusCounts.FirstOrDefault(s => s.Status == EmailDeliveryStatus.Failed)?.Count
                ?? 0,
            ["Pending"] =
                statusCounts.FirstOrDefault(s => s.Status == EmailDeliveryStatus.Pending)?.Count
                ?? 0,
            ["Cancelled"] =
                statusCounts.FirstOrDefault(s => s.Status == EmailDeliveryStatus.Cancelled)?.Count
                ?? 0,
        };

        result["SentToday"] = await allLogs.CountAsync(
            l => l.Status == EmailDeliveryStatus.Sent && l.SentAt != null && l.SentAt >= todayStart,
            ct
        );
        result["SentThisWeek"] = await allLogs.CountAsync(
            l => l.Status == EmailDeliveryStatus.Sent && l.SentAt != null && l.SentAt >= weekStart,
            ct
        );
        result["SentThisMonth"] = await allLogs.CountAsync(
            l => l.Status == EmailDeliveryStatus.Sent && l.SentAt != null && l.SentAt >= monthStart,
            ct
        );

        return result;
    }

    public async Task<int> CountAsync(System.Linq.Expressions.Expression<Func<SentEmailLog, bool>> predicate, CancellationToken ct = default) =>
        await _db.SentEmailLogs.CountAsync(predicate, ct);
}

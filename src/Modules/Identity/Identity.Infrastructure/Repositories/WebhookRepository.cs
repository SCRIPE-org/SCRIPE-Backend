using System.Text.Json;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Repositories;

/// <summary>
/// EF Core implementation of IWebhookRepository.
/// Uses IdentityDbContext for tenant-scoped webhook data.
/// </summary>
public sealed class WebhookRepository : IWebhookRepository
{
    private readonly IdentityDbContext _db;

    public WebhookRepository(IdentityDbContext db) => _db = db;

    // ─── Subscriptions ────────────────────────────────────────────────

    public async Task<WebhookSubscription?> GetByIdAsync(Guid id, CancellationToken ct) =>
        await _db.WebhookSubscriptions.FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ct);

    public async Task<List<WebhookSubscription>> GetActiveByEventAsync(
        string eventType,
        CancellationToken ct
    )
    {
        // We need client-side evaluation for the Events array filter
        // since EF can't translate JSON array contains natively.
        var allActive = await _db
            .WebhookSubscriptions.Where(s => s.IsActive && !s.IsDeleted)
            .ToListAsync(ct);

        return allActive
            .Where(s => s.Events.Contains(eventType) || s.Events.Contains("*"))
            .ToList();
    }

    public async Task<(IReadOnlyList<WebhookSubscription> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        Guid? scopeTenantId,
        CancellationToken ct
    )
    {
        var query = _db.WebhookSubscriptions.Where(s => !s.IsDeleted);

        // Scope visibility: if scopeTenantId is set, only show that tenant's webhooks
        if (scopeTenantId.HasValue)
            query = query.Where(s => s.TenantId == scopeTenantId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(s =>
                s.Url.ToLower().Contains(term)
                || (s.Description != null && s.Description.ToLower().Contains(term))
            );
        }

        if (isActive.HasValue)
            query = query.Where(s => s.IsActive == isActive.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task AddAsync(WebhookSubscription subscription, CancellationToken ct) =>
        await _db.WebhookSubscriptions.AddAsync(subscription, ct);

    public Task UpdateAsync(WebhookSubscription subscription, CancellationToken ct)
    {
        _db.WebhookSubscriptions.Update(subscription);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(WebhookSubscription subscription, CancellationToken ct)
    {
        // Hard delete — cascades to delivery logs
        _db.WebhookSubscriptions.Remove(subscription);
        return Task.CompletedTask;
    }

    // ─── Delivery Logs ────────────────────────────────────────────────

    public async Task AddDeliveryLogAsync(WebhookDeliveryLog log, CancellationToken ct) =>
        await _db.WebhookDeliveryLogs.AddAsync(log, ct);

    public async Task<(IReadOnlyList<WebhookDeliveryLog> Items, int Total)> GetDeliveryLogsAsync(
        Guid subscriptionId,
        int page,
        int pageSize,
        bool? isSuccess,
        CancellationToken ct
    )
    {
        var query = _db.WebhookDeliveryLogs.Where(l => l.SubscriptionId == subscriptionId);

        if (isSuccess.HasValue)
            query = query.Where(l => l.IsSuccess == isSuccess.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    // ─── Statistics ───────────────────────────────────────────────────

    public async Task<Dictionary<string, object>> GetDeliveryStatsAsync(
        Guid subscriptionId,
        CancellationToken ct
    )
    {
        var logs = _db.WebhookDeliveryLogs.Where(l => l.SubscriptionId == subscriptionId);

        var total = await logs.CountAsync(ct);
        var success = await logs.CountAsync(l => l.IsSuccess, ct);
        var failed = total - success;
        var avgLatency = total > 0 ? await logs.AverageAsync(l => l.LatencyMs, ct) : 0;

        var sub = await _db
            .WebhookSubscriptions.Where(s => s.Id == subscriptionId)
            .Select(s => s.ConsecutiveFailures)
            .FirstOrDefaultAsync(ct);

        return new Dictionary<string, object>
        {
            ["TotalDeliveries"] = total,
            ["Successful"] = success,
            ["Failed"] = failed,
            ["SuccessRate"] = total > 0 ? Math.Round((double)success / total * 100, 1) : 0,
            ["AvgLatencyMs"] = Math.Round(avgLatency, 1),
            ["ConsecutiveFailures"] = sub,
        };
    }

    // ─── Hierarchy ──────────────────────────────────────────────────────

    public async Task<bool> IsDescendantTenantAsync(
        Guid parentTenantId,
        Guid eventTenantId,
        CancellationToken ct
    )
    {
        // Look up event tenant's HierarchyPath and check if it contains the parent's ID
        var hierarchyPath = await _db
            .Tenants.Where(t => t.Id == eventTenantId && !t.IsDeleted)
            .Select(t => t.HierarchyPath)
            .FirstOrDefaultAsync(ct);

        if (string.IsNullOrEmpty(hierarchyPath))
            return false;

        return hierarchyPath.Contains(parentTenantId.ToString());
    }
}

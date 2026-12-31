// FILE-EXCEPTION: file length
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Infrastructure.Persistence.Repositories;

/// <summary>
/// Webhook subscription repository implementation.
/// </summary>
public sealed class WebhookRepository : IWebhookRepository
{
    private readonly IntegrationsDbContext _db;
    private readonly ITenantHierarchyService _tenantHierarchyService;
    private readonly IRlsElevationScope? _rlsElevation;
    private readonly ICurrentUser? _currentUser;

    public WebhookRepository(
        IntegrationsDbContext db,
        ITenantHierarchyService tenantHierarchyService,
        IRlsElevationScope? rlsElevation = null,
        ICurrentUser? currentUser = null
    )
    {
        _db = db;
        _tenantHierarchyService = tenantHierarchyService;
        _rlsElevation = rlsElevation;
        _currentUser = currentUser;
    }

    private IDisposable BeginElevation(RlsElevationReason reason, string operation) =>
        _rlsElevation?.Begin(reason, operation)
        ?? RlsElevationScope.BeginAmbient(reason, operation);

    public async Task<WebhookSubscription?> GetByIdAsync(Guid id, CancellationToken ct) =>
        await _db.WebhookSubscriptions.FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ct);

    public async Task<WebhookSubscription?> GetByIdIgnoreFiltersAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        using var rlsScope = BeginElevation(
            RlsElevationReason.BackgroundJob,
            "WebhookRepository.GetByIdIgnoreFilters"
        );
        return await _db
            .WebhookSubscriptions.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ct);
    }

    public async Task<List<WebhookSubscription>> GetActiveByEventAsync(
        string eventType,
        CancellationToken ct
    )
    {
        using var rlsScope = BeginElevation(
            RlsElevationReason.BackgroundJob,
            "WebhookRepository.GetActiveByEvent"
        );
        // Client-side evaluation for Events JSON array filter
        // since EF can't translate JSON array contains natively.
        var allActive = await _db
            .WebhookSubscriptions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.IsActive && !s.IsDeleted)
            .ToListAsync(ct);

        return allActive
            .Where(s =>
                (
                    s.Events.Contains(eventType, StringComparer.OrdinalIgnoreCase)
                    && (
                        s.IsSystemScope
                        || !s.SubscribeAllEvents
                        || !Core.Application.Features.Webhooks.WebhookSubscriptionPolicy.IsPlatformOnlyEvent(
                            eventType
                        )
                    )
                )
                || (
                    s.Events.Contains("*")
                    && (
                        s.IsSystemScope
                        || (
                            !s.SubscribeAllEvents
                            && !Core.Application.Features.Webhooks.WebhookSubscriptionPolicy.IsPlatformOnlyEvent(
                                eventType
                            )
                        )
                    )
                )
            )
            .ToList();
    }

    public async Task<(IReadOnlyList<WebhookSubscription> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        Guid? scopeTenantId,
        CancellationToken ct,
        WebhookEnvironment? environment = null
    )
    {
        var query = _db.WebhookSubscriptions.AsNoTracking().Where(s => !s.IsDeleted);

        if (scopeTenantId.HasValue)
            query = query.Where(s => s.TenantId == scopeTenantId.Value);

        if (environment.HasValue)
            query = query.Where(s => s.Environment == environment.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(s =>
                s.Url.ToLower().Contains(term)
                || (s.Name != null && s.Name.ToLower().Contains(term))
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
        _db.WebhookSubscriptions.Remove(subscription);
        return Task.CompletedTask;
    }

    private bool IsAuthorizedPlatformGlobal() =>
        _currentUser is { IsSystemProtectedUser: true }
        && !_currentUser.ClaimTenantId.HasValue
        && !_currentUser.EffectiveTenantId.HasValue;

    public async Task<List<WebhookSubscription>> GetAllByTenantAsync(
        Guid? scopeTenantId,
        CancellationToken ct
    )
    {
        if (!scopeTenantId.HasValue)
        {
            if (!IsAuthorizedPlatformGlobal())
                return [];

            using var globalRlsScope = BeginElevation(
                RlsElevationReason.PlatformCrossTenant,
                "WebhookRepository.GetAllByTenant"
            );
            return await _db
                .WebhookSubscriptions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => !s.IsDeleted)
                .ToListAsync(ct);
        }

        return await _db
            .WebhookSubscriptions.AsNoTracking()
            .Where(s => !s.IsDeleted && s.TenantId == scopeTenantId.Value)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Update ONLY non-stats fields via atomic SQL UPDATE.
    /// Prevents EF Change Tracker from overwriting TotalDeliveries/SuccessfulDeliveries/FailedDeliveries
    /// that were set by IncrementStatsAtomicAsync.
    /// </summary>
    public async Task UpdateSubscriptionStatusAsync(
        WebhookSubscription subscription,
        CancellationToken ct
    )
    {
        using var rlsScope = BeginElevation(
            RlsElevationReason.BackgroundJob,
            "WebhookRepository.UpdateSubscriptionStatus"
        );
        await _db
            .WebhookSubscriptions.IgnoreQueryFilters()
            .Where(s => s.Id == subscription.Id && !s.IsDeleted)
            .ExecuteUpdateAsync(
                setter =>
                    setter
                        .SetProperty(s => s.ConsecutiveFailures, subscription.ConsecutiveFailures)
                        .SetProperty(s => s.LastDeliveryAt, subscription.LastDeliveryAt)
                        .SetProperty(s => s.LastDeliveryStatus, subscription.LastDeliveryStatus)
                        .SetProperty(s => s.IsActive, subscription.IsActive)
                        .SetProperty(
                            s => s.MaxConsecutiveFailures,
                            subscription.MaxConsecutiveFailures
                        ),
                ct
            );
    }

    /// <summary>
    /// BUG-08 fix: Atomic SQL UPDATE to prevent read-modify-write race conditions on stats.
    /// Uses ExecuteUpdateAsync to issue a single UPDATE SET col = col + 1 statement.
    /// </summary>
    public async Task IncrementStatsAtomicAsync(
        Guid subscriptionId,
        bool incrementTotal,
        bool incrementSuccess,
        bool incrementFailed,
        CancellationToken ct
    )
    {
        using var rlsScope = BeginElevation(
            RlsElevationReason.BackgroundJob,
            "WebhookRepository.IncrementStatsAtomic"
        );
        await _db
            .WebhookSubscriptions.IgnoreQueryFilters()
            .Where(s => s.Id == subscriptionId && !s.IsDeleted)
            .ExecuteUpdateAsync(
                setter =>
                    setter
                        .SetProperty(
                            s => s.TotalDeliveries,
                            s => incrementTotal ? s.TotalDeliveries + 1 : s.TotalDeliveries
                        )
                        .SetProperty(
                            s => s.SuccessfulDeliveries,
                            s =>
                                incrementSuccess
                                    ? s.SuccessfulDeliveries + 1
                                    : s.SuccessfulDeliveries
                        )
                        .SetProperty(
                            s => s.FailedDeliveries,
                            s => incrementFailed ? s.FailedDeliveries + 1 : s.FailedDeliveries
                        ),
                ct
            );
    }

    // ─── Delivery Logs ────────────────────────────────────────────────

    public async Task AddDeliveryLogAsync(WebhookDeliveryLog log, CancellationToken ct) =>
        await _db.WebhookDeliveryLogs.AddAsync(log, ct);

    public Task UpdateDeliveryLogAsync(WebhookDeliveryLog log, CancellationToken ct)
    {
        _db.WebhookDeliveryLogs.Update(log);
        return Task.CompletedTask;
    }

    public async Task<WebhookDeliveryLog?> GetDeliveryLogByIdAsync(
        Guid logId,
        CancellationToken ct
    ) => await _db.WebhookDeliveryLogs.FirstOrDefaultAsync(l => l.Id == logId, ct);

    public async Task<(IReadOnlyList<WebhookDeliveryLog> Items, int Total)> GetDeliveryLogsAsync(
        Guid subscriptionId,
        int page,
        int pageSize,
        bool? isSuccess,
        DeliveryStatus? status,
        CancellationToken ct
    )
    {
        var query = _db.WebhookDeliveryLogs.Where(l => l.SubscriptionId == subscriptionId);

        if (isSuccess.HasValue)
            query = query.Where(l => l.IsSuccess == isSuccess.Value);

        if (status.HasValue)
            query = query.Where(l => l.Status == status.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    // ─── Retry Queue ─────────────────────────────────────────────────

    public async Task<List<WebhookDeliveryLog>> GetDueRetriesAsync(
        int batchSize,
        CancellationToken ct
    )
    {
        var now = DateTime.UtcNow;

        // WebhookRetryJob runs with no ambient tenant (CurrentTenantId resolves to null), so
        // the ambient WebhookDeliveryLog tenant filter (via the owning subscription) would
        // otherwise silently collapse this to global-scope subscriptions only, starving every
        // real tenant's retries — the same "NEW-P0-4" shape already fixed once for the
        // subscription lookup in this same job (see WebhookRetryJob.cs). This job re-derives
        // and re-checks the subscription itself (via GetByIdIgnoreFiltersAsync) before acting,
        // so bypassing here is safe.
        using var rlsScope = BeginElevation(
            RlsElevationReason.BackgroundJob,
            "WebhookRepository.GetDueRetries"
        );
        return await _db
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l =>
                l.Status == DeliveryStatus.Retrying && l.NextRetryAt != null && l.NextRetryAt <= now
            )
            .OrderBy(l => l.NextRetryAt) // Process oldest first
            .Take(batchSize)
            .ToListAsync(ct);
    }

    public async Task<bool> TryClaimRetryAsync(
        Guid logId,
        DateTime utcNow,
        DateTime leaseUntilUtc,
        CancellationToken ct = default
    )
    {
        using var rlsScope = BeginElevation(
            RlsElevationReason.BackgroundJob,
            "WebhookRepository.TryClaimRetry"
        );
        var affected = await _db
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .Where(l =>
                l.Id == logId
                && l.Status == DeliveryStatus.Retrying
                && l.NextRetryAt != null
                && l.NextRetryAt <= utcNow
            )
            .ExecuteUpdateAsync(
                setter => setter.SetProperty(l => l.NextRetryAt, leaseUntilUtc),
                ct
            );

        return affected == 1;
    }

    public async Task<bool> TryCompleteRetryAsync(
        WebhookDeliveryLog log,
        DateTime expectedLeaseUntilUtc,
        CancellationToken ct = default
    )
    {
        using var rlsScope = BeginElevation(
            RlsElevationReason.BackgroundJob,
            "WebhookRepository.TryCompleteRetry"
        );
        var affected = await _db
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .Where(l =>
                l.Id == log.Id
                && l.Status == DeliveryStatus.Retrying
                && l.NextRetryAt == expectedLeaseUntilUtc
            )
            .ExecuteUpdateAsync(
                setter =>
                    setter
                        .SetProperty(l => l.AttemptNumber, log.AttemptNumber)
                        .SetProperty(l => l.HttpStatusCode, log.HttpStatusCode)
                        .SetProperty(l => l.ResponseBody, log.ResponseBody)
                        .SetProperty(l => l.ErrorMessage, log.ErrorMessage)
                        .SetProperty(l => l.LatencyMs, log.LatencyMs)
                        .SetProperty(l => l.IsSuccess, log.IsSuccess)
                        .SetProperty(l => l.RequestHeaders, log.RequestHeaders)
                        .SetProperty(l => l.Status, log.Status)
                        .SetProperty(l => l.NextRetryAt, log.NextRetryAt),
                ct
            );

        return affected == 1;
    }

    // ─── Dead Letter Queue ───────────────────────────────────────────

    public async Task<(IReadOnlyList<WebhookDeliveryLog> Items, int Total)> GetDeadLettersAsync(
        Guid subscriptionId,
        int page,
        int pageSize,
        CancellationToken ct
    )
    {
        var query = _db.WebhookDeliveryLogs.Where(l =>
            l.SubscriptionId == subscriptionId && l.Status == DeliveryStatus.DeadLettered
        );

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(l => l.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    private const int MaxDeadLetterReplayBatchSize = 100;

    public async Task<List<WebhookDeliveryLog>> GetAllDeadLettersAsync(
        Guid subscriptionId,
        CancellationToken ct
    )
    {
        return await _db
            .WebhookDeliveryLogs.Where(l =>
                l.SubscriptionId == subscriptionId && l.Status == DeliveryStatus.DeadLettered
            )
            .OrderBy(l => l.CreatedAt)
            .Take(MaxDeadLetterReplayBatchSize)
            .ToListAsync(ct);
    }

    // ─── Analytics ───────────────────────────────────────────────────

    public async Task<List<DailyDeliveryStatsRow>> GetDailyStatsAsync(
        Guid subscriptionId,
        DateTime fromDate,
        DateTime toDate,
        CancellationToken ct
    )
    {
        // EF Core cannot translate GroupBy + DateOnly.FromDateTime + multiple aggregates to SQL.
        // Fetch only the 3 columns needed (server-side filtering + projection), then group in-memory.
        // Dataset is bounded: max 30 days × 1 subscription, so client-side grouping is safe.
        var rawLogs = await _db
            .WebhookDeliveryLogs.AsNoTracking()
            .Where(l =>
                l.SubscriptionId == subscriptionId
                && l.CreatedAt >= fromDate
                && l.CreatedAt <= toDate
            )
            .Select(l => new
            {
                l.CreatedAt,
                l.IsSuccess,
                l.LatencyMs,
            })
            .ToListAsync(ct);

        return rawLogs
            .GroupBy(l => DateOnly.FromDateTime(l.CreatedAt))
            .Select(g => new DailyDeliveryStatsRow(
                g.Key,
                g.Count(),
                g.Count(l => l.IsSuccess),
                g.Count(l => !l.IsSuccess),
                g.Average(l => (double)l.LatencyMs)
            ))
            .OrderBy(r => r.Date)
            .ToList();
    }

    public async Task<WebhookAnalyticsSummary> GetAnalyticsSummaryAsync(
        Guid subscriptionId,
        CancellationToken ct
    )
    {
        var logs = _db
            .WebhookDeliveryLogs.AsNoTracking()
            .Where(l => l.SubscriptionId == subscriptionId);

        var totalEvents = await logs.CountAsync(ct);
        var delivered = await logs.CountAsync(l => l.Status == DeliveryStatus.Delivered, ct);
        var deadLettered = await logs.CountAsync(l => l.Status == DeliveryStatus.DeadLettered, ct);
        var retrying = await logs.CountAsync(l => l.Status == DeliveryStatus.Retrying, ct);
        var terminalFailed = await logs.CountAsync(l => l.Status == DeliveryStatus.Failed, ct);
        // Count every unsuccessful attempted delivery (Retrying + DeadLettered + Failed) rather than
        // duplicating DeadLetteredCount; DeadLetteredCount and RetryingCount break it down.
        var failed = retrying + deadLettered + terminalFailed;
        var avgLatency = totalEvents > 0 ? await logs.AverageAsync(l => l.LatencyMs, ct) : 0;

        // P95 latency — approximate by sorting and taking 95th percentile position
        var p95Latency = 0.0;
        if (totalEvents > 0)
        {
            var p95Index = (int)Math.Ceiling(totalEvents * 0.95) - 1;
            p95Latency = await logs.OrderBy(l => l.LatencyMs)
                .Skip(Math.Max(0, p95Index))
                .Select(l => l.LatencyMs)
                .FirstOrDefaultAsync(ct);
        }

        return new WebhookAnalyticsSummary(
            totalEvents,
            delivered,
            failed,
            deadLettered,
            retrying,
            avgLatency,
            p95Latency
        );
    }

    public async Task<WebhookHealthSummary> GetHealthSummaryAsync(
        Guid? scopeTenantId,
        CancellationToken ct
    )
    {
        var isAuthorizedPlatformGlobal =
            !scopeTenantId.HasValue
            && (
                _currentUser is null
                || (
                    _currentUser.IsSystemProtectedUser
                    && !_currentUser.ClaimTenantId.HasValue
                    && !_currentUser.EffectiveTenantId.HasValue
                )
            );
        using var rlsScope = isAuthorizedPlatformGlobal
            ? BeginElevation(
                RlsElevationReason.PlatformCrossTenant,
                "WebhookRepository.GetHealthSummary"
            )
            : null;
        var subsQuery = _db.WebhookSubscriptions.AsNoTracking().Where(s => !s.IsDeleted);

        if (scopeTenantId.HasValue)
            subsQuery = subsQuery.Where(s => s.TenantId == scopeTenantId.Value);

        var activeEndpoints = await subsQuery.CountAsync(s => s.IsActive, ct);
        var disabledEndpoints = await subsQuery.CountAsync(s => !s.IsActive, ct);
        var autoDisabled = await subsQuery.CountAsync(
            s => !s.IsActive && s.LastDeliveryStatus == "Auto-disabled",
            ct
        );

        // Total stats from subscriptions
        var totalSuccess = await subsQuery.SumAsync(s => s.SuccessfulDeliveries, ct);
        var totalFailed = await subsQuery.SumAsync(s => s.FailedDeliveries, ct);
        var totalAll = totalSuccess + totalFailed;
        var successRate = totalAll > 0 ? (double)totalSuccess / totalAll * 100 : 0;

        // Last 24h stats from delivery logs.
        // IgnoreQueryFilters(): this method already does its OWN correct tenant scoping right
        // below — Contains(tenantSubIds) when scoped, intentionally system-wide (every
        // tenant's logs) when scopeTenantId is null for a system user's platform health view.
        // The ambient WebhookDeliveryLog filter (keyed off the CALLER's CurrentTenantId) would
        // otherwise silently narrow the system-wide branch to global-scope subscriptions only
        // — the same class of bug already fixed once for WebhookRetryJob (see
        // GetDueRetriesAsync above) — so it must be bypassed here in both branches.
        var last24h = DateTime.UtcNow.AddHours(-24);
        var logsQuery = _db
            .WebhookDeliveryLogs.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(l => l.CreatedAt >= last24h);

        // Scope logs to tenant's subscriptions
        if (scopeTenantId.HasValue)
        {
            var tenantSubIds = await subsQuery.Select(s => s.Id).ToListAsync(ct);
            logsQuery = logsQuery.Where(l => tenantSubIds.Contains(l.SubscriptionId));
        }

        var last24hTotal = await logsQuery.CountAsync(ct);
        var last24hDelivered = await logsQuery.CountAsync(l => l.IsSuccess, ct);
        var last24hFailed = last24hTotal - last24hDelivered;

        // Dead-lettered and retrying counts (system-wide, not just last 24h) — same
        // IgnoreQueryFilters() reasoning as logsQuery above.
        var allLogsQuery = _db.WebhookDeliveryLogs.AsNoTracking().IgnoreQueryFilters();
        if (scopeTenantId.HasValue)
        {
            var tenantSubIds = await subsQuery.Select(s => s.Id).ToListAsync(ct);
            allLogsQuery = allLogsQuery.Where(l => tenantSubIds.Contains(l.SubscriptionId));
        }

        var totalDeadLettered = await allLogsQuery.CountAsync(
            l => l.Status == DeliveryStatus.DeadLettered,
            ct
        );
        var totalRetrying = await allLogsQuery.CountAsync(
            l => l.Status == DeliveryStatus.Retrying,
            ct
        );

        var avgLatency = last24hTotal > 0 ? await logsQuery.AverageAsync(l => l.LatencyMs, ct) : 0;

        return new WebhookHealthSummary(
            activeEndpoints,
            disabledEndpoints,
            autoDisabled,
            Math.Round(successRate, 1),
            last24hTotal,
            last24hDelivered,
            last24hFailed,
            totalDeadLettered,
            totalRetrying,
            Math.Round(avgLatency, 1)
        );
    }

    public async Task<IReadOnlyList<WebhookDashboardLogRow>> GetDashboardLogMetricsAsync(
        Guid? scopeTenantId,
        DateTime fromUtc,
        DateTime toUtc,
        IReadOnlyCollection<Guid> subscriptionIds,
        CancellationToken ct = default
    )
    {
        if (subscriptionIds.Count == 0)
            return [];

        if (!scopeTenantId.HasValue)
        {
            if (!IsAuthorizedPlatformGlobal())
                return [];

            using var globalRlsScope = BeginElevation(
                RlsElevationReason.PlatformCrossTenant,
                "WebhookRepository.GetDashboardLogMetrics"
            );
            return await _db
                .WebhookDeliveryLogs.AsNoTracking()
                .IgnoreQueryFilters()
                .Where(l =>
                    subscriptionIds.Contains(l.SubscriptionId)
                    && l.CreatedAt >= fromUtc
                    && l.CreatedAt <= toUtc
                )
                .Select(l => new WebhookDashboardLogRow(
                    l.SubscriptionId,
                    l.CreatedAt,
                    l.IsSuccess,
                    l.Status,
                    l.LatencyMs
                ))
                .ToListAsync(ct);
        }

        return await _db
            .WebhookDeliveryLogs.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(l =>
                subscriptionIds.Contains(l.SubscriptionId)
                && l.TenantId == scopeTenantId.Value
                && l.CreatedAt >= fromUtc
                && l.CreatedAt <= toUtc
            )
            .Select(l => new WebhookDashboardLogRow(
                l.SubscriptionId,
                l.CreatedAt,
                l.IsSuccess,
                l.Status,
                l.LatencyMs
            ))
            .ToListAsync(ct);
    }

    public async Task<(
        IReadOnlyList<WebhookRecentDeliveryRow> Items,
        int TotalCount
    )> GetRecentDeliveriesAsync(
        Guid? scopeTenantId,
        string statusFilter,
        int limit,
        WebhookEnvironment? environment = null,
        CancellationToken ct = default
    )
    {
        if (!scopeTenantId.HasValue && !IsAuthorizedPlatformGlobal())
            return ([], 0);

        using var globalRlsScope = scopeTenantId.HasValue
            ? null
            : BeginElevation(
                RlsElevationReason.PlatformCrossTenant,
                "WebhookRepository.GetRecentDeliveries"
            );

        var subsQuery = _db
            .WebhookSubscriptions.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(s => !s.IsDeleted);
        subsQuery = scopeTenantId.HasValue
            ? subsQuery.Where(s => s.TenantId == scopeTenantId.Value)
            : subsQuery;
        if (environment.HasValue)
        {
            subsQuery = subsQuery.Where(s => s.Environment == environment.Value);
        }

        var subMetadata = await subsQuery
            .Select(s => new { s.Id, s.Name })
            .ToListAsync(ct);
        if (subMetadata.Count == 0)
            return ([], 0);

        var subIds = subMetadata.Select(static s => s.Id).ToList();
        var subNames = subMetadata.ToDictionary(static s => s.Id, static s => s.Name);

        var logsQuery = _db
            .WebhookDeliveryLogs.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(l => subIds.Contains(l.SubscriptionId));
        if (scopeTenantId.HasValue)
        {
            logsQuery = logsQuery.Where(l => l.TenantId == scopeTenantId.Value);
        }

        logsQuery = statusFilter switch
        {
            "failed" => logsQuery.Where(l =>
                l.Status == DeliveryStatus.Retrying
                || l.Status == DeliveryStatus.DeadLettered
                || l.Status == DeliveryStatus.Failed
            ),
            "retrying" => logsQuery.Where(l => l.Status == DeliveryStatus.Retrying),
            _ => logsQuery,
        };

        var totalCount = await logsQuery.CountAsync(ct);
        var rawRows = await logsQuery
            .OrderByDescending(l => l.CreatedAt)
            .Take(Math.Clamp(limit, 1, 100))
            .Select(l => new
            {
                l.Id,
                l.SubscriptionId,
                l.RequestUrl,
                l.EventType,
                l.Status,
                l.HttpStatusCode,
                l.AttemptNumber,
                l.MaxAttempts,
                l.LatencyMs,
                l.IsSuccess,
                l.ErrorMessage,
                l.CreatedAt,
            })
            .ToListAsync(ct);

        var items = rawRows
            .Select(l => new WebhookRecentDeliveryRow(
                l.Id,
                l.SubscriptionId,
                subNames.GetValueOrDefault(l.SubscriptionId),
                l.RequestUrl,
                l.EventType,
                l.Status,
                l.HttpStatusCode,
                l.AttemptNumber,
                l.MaxAttempts,
                l.LatencyMs,
                l.IsSuccess,
                l.ErrorMessage,
                l.CreatedAt
            ))
            .ToList();

        return (items, totalCount);
    }

    // ─── Cleanup ─────────────────────────────────────────────────────

    public async Task<int> CleanupOldLogsAsync(
        DateTime cutoffDate,
        int batchSize,
        CancellationToken ct
    )
    {
        // WebhookLogCleanupJob runs with no ambient tenant, so — same reasoning as
        // GetDueRetriesAsync above — this must bypass the ambient WebhookDeliveryLog tenant
        // filter or it would silently stop cleaning up every real tenant's old logs and only
        // ever touch global-scope subscriptions' logs. This job's whole purpose is a
        // system-wide sweep across every tenant, so bypassing here is correct, not just safe.
        // NEVER delete Retrying or DeadLettered — only Delivered, Failed, and Pending (completed)
        using var rlsScope = BeginElevation(
            RlsElevationReason.BackgroundJob,
            "WebhookRepository.CleanupOldLogs"
        );
        return await _db
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .Where(l =>
                l.CreatedAt < cutoffDate
                && l.Status != DeliveryStatus.Retrying
                && l.Status != DeliveryStatus.DeadLettered
            )
            .OrderBy(l => l.CreatedAt)
            .Take(batchSize)
            .ExecuteDeleteAsync(ct);
    }

    // ─── Statistics ───────────────────────────────────────────────────

    public async Task<Dictionary<string, object>> GetDeliveryStatsAsync(
        Guid subscriptionId,
        CancellationToken ct
    )
    {
        var logs = _db
            .WebhookDeliveryLogs.AsNoTracking()
            .Where(l => l.SubscriptionId == subscriptionId);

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
        return await _tenantHierarchyService.IsDescendantOrSameAsync(
            parentTenantId,
            eventTenantId,
            ct
        );
    }
}

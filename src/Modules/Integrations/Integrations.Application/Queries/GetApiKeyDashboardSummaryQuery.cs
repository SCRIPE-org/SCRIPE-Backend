using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;
using Integrations.Domain.Services;

namespace Integrations.Application.Queries;

/// <summary>
/// Returns tenant-scoped KPI counts, gap-filled daily usage trends, top 5 usage rankings,
/// and per-key rolling-cycle quota usage for the API Keys dashboard.
/// </summary>
public sealed record GetApiKeyDashboardSummaryQuery(
    Guid TenantId,
    int Days = 30,
    ApiKeyEnvironment? Environment = null
) : IQuery<Result<ApiKeyDashboardSummaryResponse>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";

    /// <inheritdoc />
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];
}

/// <summary>
/// Handler for <see cref="GetApiKeyDashboardSummaryQuery"/>.
/// </summary>
public sealed class GetApiKeyDashboardSummaryQueryHandler
    : IRequestHandler<GetApiKeyDashboardSummaryQuery, Result<ApiKeyDashboardSummaryResponse>>
{
    private const int MinDays = 1;
    private const int MaxDays = 90;
    private const int MaxPerKeyEntries = 500;
    private const int TopKeyCount = 5;

    private readonly IApiKeyInsightsRepository _repository;
    private readonly IApiKeyCounterStore _counterStore;
    private readonly IIdEncryptionService _idEncryption;
    private readonly TimeProvider _clock;

    public GetApiKeyDashboardSummaryQueryHandler(
        IApiKeyInsightsRepository repository,
        IApiKeyCounterStore counterStore,
        IIdEncryptionService idEncryption,
        TimeProvider? clock = null
    )
    {
        _repository = repository;
        _counterStore = counterStore;
        _idEncryption = idEncryption;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<Result<ApiKeyDashboardSummaryResponse>> Handle(
        GetApiKeyDashboardSummaryQuery request,
        CancellationToken ct
    )
    {
        if (request.Environment.HasValue && !Enum.IsDefined(request.Environment.Value))
        {
            return Result.Failure<ApiKeyDashboardSummaryResponse>(
                Error.Validation(
                    "ApiKey.InvalidEnvironment",
                    "Environment must be Production, Staging, or Development."
                )
            );
        }

        var days = Math.Clamp(request.Days, MinDays, MaxDays);
        var now = _clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var currentStart = today.AddDays(-(days - 1));
        var previousEnd = currentStart.AddDays(-1);
        var previousStart = previousEnd.AddDays(-(days - 1));

        var keys = await _repository.GetTenantKeysAsync(request.TenantId, request.Environment, ct);
        var totalKeys = keys.Count;
        var activeKeys = keys.Count(k => !k.IsRevoked && !k.IsExpiredAt(now));
        var expiredKeys = keys.Count(k => !k.IsRevoked && k.IsExpiredAt(now));
        var revokedKeys = keys.Count(k => k.IsRevoked);
        var activeSharePct =
            totalKeys > 0 ? Math.Round((double)activeKeys / totalKeys * 100.0, 1) : 0.0;

        var keyIds = keys.Select(k => k.Id).ToList();
        var dailyStats = await _repository.GetDailyStatsAsync(
            request.TenantId,
            keyIds,
            previousStart,
            today,
            ct
        );

        // Live overlay for today in case ApiKeyStatsAggregatorJob has not rolled up recent logs yet.
        var todayStartUtc = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var todayEndUtc = todayStartUtc.AddDays(1);
        var liveToday = await _repository.GetUsageAggregatesByDayAsync(
            request.TenantId,
            keyIds,
            todayStartUtc,
            todayEndUtc,
            ct
        );

        // Merge per-(key, date) taking the fresher/larger total for today to avoid double-counting.
        var merged =
            new Dictionary<(Guid KeyId, DateOnly Date), (long Total, long Success, long Errors, double AvgMs)>();
        foreach (var stat in dailyStats)
        {
            merged[(stat.ApiKeyId, stat.Date)] = (
                stat.TotalHits,
                stat.SuccessHits,
                stat.FailureHits,
                stat.AvgResponseTimeMs
            );
        }

        foreach (var live in liveToday)
        {
            if (
                !merged.TryGetValue((live.ApiKeyId, live.Date), out var existing)
                || live.Total > existing.Total
            )
            {
                merged[(live.ApiKeyId, live.Date)] = (
                    live.Total,
                    live.Success,
                    live.Errors,
                    live.AvgLatencyMs
                );
            }
        }

        long totalRequestsPeriod = 0;
        long previousPeriodRequests = 0;
        var requestsByKey = new Dictionary<Guid, long>(keyIds.Count);
        var dailyBuckets = new Dictionary<DateOnly, (long Total, long Success, long Errors, double LatencyWeight, long LatencyDenom)>();

        foreach (var ((keyId, date), row) in merged)
        {
            if (date >= currentStart && date <= today)
            {
                totalRequestsPeriod += row.Total;
                requestsByKey[keyId] = requestsByKey.TryGetValue(keyId, out var acc)
                    ? acc + row.Total
                    : row.Total;

                dailyBuckets.TryGetValue(date, out var bucket);
                dailyBuckets[date] = (
                    bucket.Total + row.Total,
                    bucket.Success + row.Success,
                    bucket.Errors + row.Errors,
                    bucket.LatencyWeight + (row.AvgMs * row.Total),
                    bucket.LatencyDenom + row.Total
                );
            }
            else if (date >= previousStart && date <= previousEnd)
            {
                previousPeriodRequests += row.Total;
            }
        }

        double? deltaPct =
            previousPeriodRequests > 0
                ? Math.Round(
                    (double)(totalRequestsPeriod - previousPeriodRequests)
                        / previousPeriodRequests
                        * 100.0,
                    1
                )
                : null;

        var dailyTrend = new List<ApiKeyDailyTrendPoint>(days);
        for (var i = 0; i < days; i++)
        {
            var date = currentStart.AddDays(i);
            dailyBuckets.TryGetValue(date, out var bucket);
            var avgLatency =
                bucket.LatencyDenom > 0
                    ? Math.Round(bucket.LatencyWeight / bucket.LatencyDenom, 2)
                    : 0.0;

            dailyTrend.Add(
                new ApiKeyDailyTrendPoint(
                    date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    bucket.Total,
                    bucket.Success,
                    bucket.Errors,
                    avgLatency
                )
            );
        }

        // Resolve current-cycle hits via unified IApiKeyCounterStore + ApiKeyQuotaWindow (graceful DB fallback).
        var cycleHitsByKey = new Dictionary<Guid, long>(keyIds.Count);
        var fallbackByWindow = new Dictionary<(DateTime Start, DateTime End), List<Guid>>();

        foreach (var key in keys)
        {
            if (key.IsRevoked)
                continue;

            var window = ApiKeyQuotaWindow.Resolve(now, key.QuotaResetDay);
            long? cached = null;
            try
            {
                cached = await _counterStore.GetAsync(window.CacheKey(key.Id), ct);
            }
            catch (ApiKeyCounterUnavailableException)
            {
                // Dashboard reads degrade gracefully to DB usage logs while middleware stays fail-closed.
                cached = null;
            }

            if (cached is >= 0)
            {
                cycleHitsByKey[key.Id] = cached.Value;
            }
            else
            {
                var windowKey = (window.CycleStartUtc, window.CycleEndUtc);
                if (!fallbackByWindow.TryGetValue(windowKey, out var group))
                {
                    group = [];
                    fallbackByWindow[windowKey] = group;
                }
                group.Add(key.Id);
            }
        }

        foreach (var ((cycleStart, cycleEnd), groupIds) in fallbackByWindow)
        {
            var counts = await _repository.GetNonBlockedUsageCountsAsync(
                request.TenantId,
                groupIds,
                cycleStart,
                cycleEnd,
                ct
            );
            foreach (var id in groupIds)
            {
                cycleHitsByKey[id] = counts.TryGetValue(id, out var c) ? c : 0L;
            }
        }

        var nearLimitKeyIds = new List<string>();
        var perKeyUsageAll = new List<(ApiKey Key, ApiKeyPeriodUsageItem Item)>(keys.Count);

        foreach (var key in keys)
        {
            var reqs = requestsByKey.TryGetValue(key.Id, out var r) ? r : 0L;
            var cycleHits = cycleHitsByKey.TryGetValue(key.Id, out var ch) ? ch : 0L;
            var quotaPct =
                key.MonthlyQuota is > 0
                    ? Math.Round((double)cycleHits / key.MonthlyQuota.Value * 100.0, 1)
                    : 0.0;
            var isNearLimit =
                !key.IsRevoked
                && !key.IsExpiredAt(now)
                && key.MonthlyQuota is > 0
                && quotaPct >= key.AlertThresholdPercent;

            var encryptedId = _idEncryption.Encrypt(key.Id);
            if (isNearLimit)
                nearLimitKeyIds.Add(encryptedId);

            perKeyUsageAll.Add(
                (
                    key,
                    new ApiKeyPeriodUsageItem(
                        KeyId: encryptedId,
                        RequestsInPeriod: reqs,
                        CurrentCycleHits: cycleHits,
                        MonthlyQuota: key.MonthlyQuota,
                        QuotaUsedPercent: quotaPct,
                        AlertThresholdPercent: key.AlertThresholdPercent,
                        IsNearLimit: isNearLimit
                    )
                )
            );
        }

        var orderedUsage = perKeyUsageAll
            .OrderByDescending(x => x.Item.RequestsInPeriod)
            .ThenByDescending(x => x.Item.CurrentCycleHits)
            .ThenByDescending(x => x.Key.CreatedAt)
            .ToList();

        var topKeys = orderedUsage
            .Take(TopKeyCount)
            .Select(x =>
            {
                var sharePct =
                    totalRequestsPeriod > 0
                        ? Math.Round(
                            (double)x.Item.RequestsInPeriod / totalRequestsPeriod * 100.0,
                            1
                        )
                        : 0.0;
                return new ApiKeyTopUsageItem(
                    Id: x.Item.KeyId,
                    Name: x.Key.Name,
                    Prefix: x.Key.Prefix,
                    Environment: x.Key.Environment,
                    UseCase: x.Key.UseCase,
                    IconKey: x.Key.IconKey,
                    IconColor: x.Key.IconColor,
                    RequestsInPeriod: x.Item.RequestsInPeriod,
                    SharePct: sharePct,
                    IsNearLimit: x.Item.IsNearLimit,
                    QuotaUsedPercent: x.Item.QuotaUsedPercent
                );
            })
            .ToList();

        var perKeyUsage = orderedUsage
            .Take(MaxPerKeyEntries)
            .Select(x => x.Item)
            .ToList();

        return Result<ApiKeyDashboardSummaryResponse>.Success(
            new ApiKeyDashboardSummaryResponse(
                Days: days,
                TotalKeys: totalKeys,
                ActiveKeys: activeKeys,
                ActiveSharePct: activeSharePct,
                NearLimitCount: nearLimitKeyIds.Count,
                ExpiredKeys: expiredKeys,
                RevokedKeys: revokedKeys,
                TotalRequestsPeriod: totalRequestsPeriod,
                PreviousPeriodRequests: previousPeriodRequests,
                DeltaPct: deltaPct,
                DailyTrend: dailyTrend,
                TopKeys: topKeys,
                PerKeyUsage: perKeyUsage,
                NearLimitKeyIds: nearLimitKeyIds
            )
        );
    }
}

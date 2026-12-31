using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Integrations.Application.DTOs;
using Integrations.Domain.Interfaces;

namespace Integrations.Application.Queries;

/// <summary>
/// Represents the GetApiKeyStatsQuery type.
/// </summary>
public record GetApiKeyStatsQuery(string KeyId, Guid TenantId)
    : IQuery<Result<ApiKeyStatsResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];
}

/// <summary>
/// Represents the GetApiKeyStatsQueryHandler type.
/// </summary>
public sealed class GetApiKeyStatsQueryHandler
    : IRequestHandler<GetApiKeyStatsQuery, Result<ApiKeyStatsResponse>>
{
    private readonly IApiKeyReadRepository _repository;
    private readonly IApiKeyCounterStore _counterStore;
    private readonly IIdEncryptionService _idEncryption;
    private readonly TimeProvider _clock;
    private const int PlatformDefaultRateLimit = 100;

    public GetApiKeyStatsQueryHandler(
        IApiKeyReadRepository repository,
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

    public async Task<Result<ApiKeyStatsResponse>> Handle(
        GetApiKeyStatsQuery request,
        CancellationToken ct
    )
    {
        var decryptedKeyId = _idEncryption.TryDecrypt(request.KeyId);
        if (decryptedKeyId is null || decryptedKeyId == Guid.Empty)
            return Result.Failure<ApiKeyStatsResponse>(Error.NotFound("API key not found."));
        var keyId = decryptedKeyId.Value;

        var key = await _repository.GetByIdWithDailyStatsAsync(keyId, ct);

        if (key == null || key.TenantId != request.TenantId)
            return Result.Failure<ApiKeyStatsResponse>(Error.NotFound("API key not found."));

        // Read each counter from the single authoritative IApiKeyCounterStore (never IDistributedCache).
        var now = _clock.GetUtcNow().UtcDateTime;
        var window = Integrations.Domain.Services.ApiKeyQuotaWindow.Resolve(now, key.QuotaResetDay);
        var monthKey = window.CacheKey(keyId);
        var minuteKey = $"ratelimit:apikey:{keyId}:{now:yyyyMMddHHmm}";

        var currentMonthHits =
            await _counterStore.GetAsync(monthKey, ct) is long cachedMonthHits && cachedMonthHits >= 0
                ? cachedMonthHits
                : await _repository.CountNonBlockedUsageInRangeAsync(
                    keyId,
                    window.CycleStartUtc,
                    window.CycleEndUtc,
                    ct
                );

        var currentMinuteHits =
            await _counterStore.GetAsync(minuteKey, ct) is long minuteLong && minuteLong >= 0
                ? minuteLong
                : 0L;

        var totalHits =
            await _counterStore.GetAsync($"hits:apikey:{keyId}:total", ct) is long th && th >= 0
                ? th
                : key.TotalHits;
        var successHits =
            await _counterStore.GetAsync($"hits:apikey:{keyId}:success", ct) is long sh && sh >= 0
                ? sh
                : key.TotalSuccessHits;
        var failureHits =
            await _counterStore.GetAsync($"hits:apikey:{keyId}:failure", ct) is long fh && fh >= 0
                ? fh
                : key.TotalFailureHits;
        var blockedHits =
            await _counterStore.GetAsync($"hits:apikey:{keyId}:blocked", ct) is long bh && bh >= 0
                ? bh
                : await _repository.CountBlockedUsageAsync(keyId, ct);

        var effectiveRateLimit = key.RateLimitPerMinute ?? PlatformDefaultRateLimit;
        var successRate = totalHits > 0 ? (double)successHits / totalHits * 100 : 0;

        // Avg response time from daily stats
        var avgResponseMs = key
            .DailyStats.OrderByDescending(d => d.Date)
            .Take(30)
            .Select(d => d.AvgResponseTimeMs)
            .DefaultIfEmpty(0)
            .Average();

        var quotaUsedPercent =
            key.MonthlyQuota.HasValue && key.MonthlyQuota > 0
                ? (double)currentMonthHits / key.MonthlyQuota.Value * 100
                : 0;

        var rateLimitUsedPercent =
            effectiveRateLimit > 0 ? (double)currentMinuteHits / effectiveRateLimit * 100 : 0;

        return Result<ApiKeyStatsResponse>.Success(
            new ApiKeyStatsResponse(
                totalHits,
                successHits,
                failureHits,
                blockedHits,
                Math.Round(successRate, 1),
                Math.Round(avgResponseMs, 1),
                key.LastUsedAt,
                key.LastUsedFromIp,
                currentMonthHits,
                key.MonthlyQuota,
                Math.Round(quotaUsedPercent, 1),
                currentMinuteHits,
                effectiveRateLimit,
                Math.Round(rateLimitUsedPercent, 1)
            )
        );
    }
}

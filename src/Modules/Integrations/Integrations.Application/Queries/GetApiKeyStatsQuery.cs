using System.Globalization;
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
    private readonly ICacheService _cache;
    private readonly IIdEncryptionService _idEncryption;
    private const int PlatformDefaultRateLimit = 100;

    public GetApiKeyStatsQueryHandler(
        IApiKeyReadRepository repository,
        ICacheService cache,
        IIdEncryptionService idEncryption
    )
    {
        _repository = repository;
        _cache = cache;
        _idEncryption = idEncryption;
    }

    // Invalid cache entries use the same fallback as a miss. A real zero is authoritative.
    private static long? ParseCounter(string? value) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)
        && count >= 0
            ? count
            : null;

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

        // Read each counter independently after checking tenant ownership.
        var now = DateTime.UtcNow;
        var window = Integrations.Domain.Services.ApiKeyQuotaWindow.Resolve(now, key.QuotaResetDay);
        var monthKey = window.CacheKey(keyId);
        var minuteKey = $"ratelimit:apikey:{keyId}:{now:yyyyMMddHHmm}";

        var cachedMonthLong = await _cache.GetLongAsync(monthKey, ct);
        long currentMonthHits;
        if (cachedMonthLong is >= 0)
        {
            currentMonthHits = cachedMonthLong.Value;
        }
        else if (ParseCounter(await _cache.GetAsync<string>(monthKey, ct)) is long cachedMonthHits)
        {
            currentMonthHits = cachedMonthHits;
        }
        else
        {
            currentMonthHits = await _repository.CountNonBlockedUsageInRangeAsync(
                keyId,
                window.CycleStartUtc,
                window.CycleEndUtc,
                ct
            );
        }

        var currentMinuteHits =
            await _cache.GetLongAsync(minuteKey, ct) is long minuteLong && minuteLong >= 0
                ? minuteLong
                : ParseCounter(await _cache.GetAsync<string>(minuteKey, ct)) ?? 0L;

        var totalHitsKey = $"hits:apikey:{keyId}:total";
        var successHitsKey = $"hits:apikey:{keyId}:success";
        var failureHitsKey = $"hits:apikey:{keyId}:failure";

        var totalHits = ParseCounter(await _cache.GetAsync<string>(totalHitsKey, ct)) ?? key.TotalHits;
        var successHits =
            ParseCounter(await _cache.GetAsync<string>(successHitsKey, ct)) ?? key.TotalSuccessHits;
        var failureHits =
            ParseCounter(await _cache.GetAsync<string>(failureHitsKey, ct)) ?? key.TotalFailureHits;
        var blockedHits =
            ParseCounter(await _cache.GetAsync<string>($"hits:apikey:{keyId}:blocked", ct))
            ?? await _repository.CountBlockedUsageAsync(keyId, ct);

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

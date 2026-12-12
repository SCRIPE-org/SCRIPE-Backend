using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Application.Queries;

/// <summary>
/// Represents the GetApiKeyStatsQuery type.
/// </summary>
public record GetApiKeyStatsQuery(string KeyId, Guid TenantId)
    : IQuery<Result<ApiKeyStatsResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Enabled";
}

/// <summary>
/// Represents the GetApiKeyStatsQueryHandler type.
/// </summary>
public sealed class GetApiKeyStatsQueryHandler
    : IRequestHandler<GetApiKeyStatsQuery, Result<ApiKeyStatsResponse>>
{
    private readonly IRepository<ApiKey, Guid> _repository;
    private readonly ICacheService _cache;
    private readonly IIdEncryptionService _idEncryption;
    private const int PlatformDefaultRateLimit = 100;

    public GetApiKeyStatsQueryHandler(
        IRepository<ApiKey, Guid> repository,
        ICacheService cache,
        IIdEncryptionService idEncryption
    )
    {
        _repository = repository;
        _cache = cache;
        _idEncryption = idEncryption;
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

        var key = await _repository
            .AsQueryable()
            .Include(k => k.DailyStats)
            .FirstOrDefaultAsync(k => k.Id == keyId, ct);

        if (key == null || key.TenantId != request.TenantId)
            return Result.Failure<ApiKeyStatsResponse>(Error.NotFound("API key not found."));

        // Read Redis counters (atomic)
        var now = DateTime.UtcNow;
        var monthKey = $"quota:apikey:{keyId}:{now.Year}:{now.Month}";
        var minuteKey = $"ratelimit:apikey:{keyId}:{now:yyyyMMddHHmm}";

        var currentMonthHitsStr = await _cache.GetAsync<string>(monthKey, ct);
        var currentMinuteHitsStr = await _cache.GetAsync<string>(minuteKey, ct);

        long currentMonthHits;
        if (currentMonthHitsStr != null)
        {
            currentMonthHits = long.Parse(currentMonthHitsStr);
        }
        else
        {
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var monthEnd = monthStart.AddMonths(1);
            currentMonthHits = await _repository
                .AsQueryable()
                .Where(k => k.Id == keyId)
                .SelectMany(k => k.UsageLogs)
                .Where(l => l.RequestedAt >= monthStart && l.RequestedAt < monthEnd)
                .CountAsync(ct);
        }

        var currentMinuteHits =
            currentMinuteHitsStr != null ? long.Parse(currentMinuteHitsStr) : 0L;

        var totalHitsKey = $"hits:apikey:{keyId}:total";
        var successHitsKey = $"hits:apikey:{keyId}:success";
        var failureHitsKey = $"hits:apikey:{keyId}:failure";

        var totalHitsStr = await _cache.GetAsync<string>(totalHitsKey, ct);
        var successHitsStr = await _cache.GetAsync<string>(successHitsKey, ct);
        var failureHitsStr = await _cache.GetAsync<string>(failureHitsKey, ct);
        var blockedHitsStr = await _cache.GetAsync<string>($"hits:apikey:{keyId}:blocked", ct);

        var totalHits = totalHitsStr != null ? long.Parse(totalHitsStr) : key.TotalHits;
        var successHits =
            successHitsStr != null ? long.Parse(successHitsStr) : key.TotalSuccessHits;
        var failureHits =
            failureHitsStr != null ? long.Parse(failureHitsStr) : key.TotalFailureHits;

        long blockedHits;
        if (blockedHitsStr != null)
        {
            blockedHits = long.Parse(blockedHitsStr);
        }
        else
        {
            blockedHits = await _repository
                .AsQueryable()
                .Where(k => k.Id == keyId)
                .SelectMany(k => k.UsageLogs)
                .Where(l => l.StatusCode == 429)
                .CountAsync(ct);
        }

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

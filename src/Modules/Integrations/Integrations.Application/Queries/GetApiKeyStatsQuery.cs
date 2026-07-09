using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;
using Core.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Application.Queries;

public record GetApiKeyStatsQuery(string KeyId, Guid TenantId) : IQuery<Result<ApiKeyStatsResponse>>;

public sealed class GetApiKeyStatsQueryHandler : IRequestHandler<GetApiKeyStatsQuery, Result<ApiKeyStatsResponse>>
{
    private readonly IRepository<ApiKey, Guid> _repository;
    private readonly ICacheService _cache;
    private readonly IIdEncryptionService _idEncryption;
    private const int PlatformDefaultRateLimit = 100;

    public GetApiKeyStatsQueryHandler(IRepository<ApiKey, Guid> repository, ICacheService cache, IIdEncryptionService idEncryption)
    {
        _repository = repository;
        _cache = cache;
        _idEncryption = idEncryption;
    }

    public async Task<Result<ApiKeyStatsResponse>> Handle(GetApiKeyStatsQuery request, CancellationToken ct)
    {
        var keyId = _idEncryption.Decrypt(request.KeyId);
        if (keyId == Guid.Empty)
            return Result.Failure<ApiKeyStatsResponse>(Error.NotFound("API key not found."));

        var key = await _repository.AsQueryable()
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

        var currentMonthHits = currentMonthHitsStr != null ? long.Parse(currentMonthHitsStr) : 0L;
        var currentMinuteHits = currentMinuteHitsStr != null ? long.Parse(currentMinuteHitsStr) : 0L;

        var effectiveRateLimit = key.RateLimitPerMinute ?? PlatformDefaultRateLimit;
        var successRate = key.TotalHits > 0
            ? (double)key.TotalSuccessHits / key.TotalHits * 100
            : 0;

        // Avg response time from daily stats
        var avgResponseMs = key.DailyStats
            .OrderByDescending(d => d.Date)
            .Take(30)
            .Select(d => d.AvgResponseTimeMs)
            .DefaultIfEmpty(0)
            .Average();

        var quotaUsedPercent = key.MonthlyQuota.HasValue && key.MonthlyQuota > 0
            ? (double)currentMonthHits / key.MonthlyQuota.Value * 100
            : 0;

        var rateLimitUsedPercent = effectiveRateLimit > 0
            ? (double)currentMinuteHits / effectiveRateLimit * 100
            : 0;

        return Result<ApiKeyStatsResponse>.Success(new ApiKeyStatsResponse(
            key.TotalHits, key.TotalSuccessHits, key.TotalFailureHits,
            Math.Round(successRate, 1),
            Math.Round(avgResponseMs, 1),
            key.LastUsedAt, key.LastUsedFromIp,
            currentMonthHits, key.MonthlyQuota,
            Math.Round(quotaUsedPercent, 1),
            currentMinuteHits, effectiveRateLimit,
            Math.Round(rateLimitUsedPercent, 1)));
    }
}

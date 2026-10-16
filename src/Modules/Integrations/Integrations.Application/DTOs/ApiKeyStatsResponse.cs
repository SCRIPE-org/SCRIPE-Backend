namespace Integrations.Application.DTOs;

/// <summary>
/// Represents the ApiKeyStatsResponse type.
/// </summary>
public sealed record ApiKeyStatsResponse(
    long TotalHits,
    long TotalSuccessHits,
    long TotalFailureHits,
    long BlockedHits,
    double SuccessRatePercent,          // (SuccessHits / TotalHits) * 100
    double AvgResponseTimeMs,
    DateTime? LastUsedAt,
    string? LastUsedFromIp,
    long CurrentMonthHits,             // From Redis quota counter
    int? MonthlyQuota,                 // null = unlimited
    double MonthlyQuotaUsedPercent,    // 0 if unlimited
    long CurrentMinuteHits,            // From Redis rate limit counter
    int EffectiveRateLimitPerMinute,   // Resolved: key override or platform default
    double RateLimitUsedPercent
);

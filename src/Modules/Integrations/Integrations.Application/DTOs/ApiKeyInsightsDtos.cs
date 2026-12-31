using Integrations.Domain.Entities;

namespace Integrations.Application.DTOs;

/// <summary>Gap-filled daily usage telemetry point for API key trend charts.</summary>
public sealed record ApiKeyDailyTrendPoint(
    string Date,
    long Requests,
    long Success,
    long Errors,
    double AvgLatencyMs
);

/// <summary>Top API key ranking item for the dashboard intelligence deck.</summary>
public sealed record ApiKeyTopUsageItem(
    string Id,
    string Name,
    string Prefix,
    ApiKeyEnvironment Environment,
    string? UseCase,
    string? IconKey,
    string? IconColor,
    long RequestsInPeriod,
    double SharePct,
    bool IsNearLimit,
    double QuotaUsedPercent
);

/// <summary>Per-key usage rollup backing the list table's Usage 30d and quota bar columns.</summary>
public sealed record ApiKeyPeriodUsageItem(
    string KeyId,
    long RequestsInPeriod,
    long CurrentCycleHits,
    int? MonthlyQuota,
    double QuotaUsedPercent,
    int AlertThresholdPercent,
    bool IsNearLimit
);

/// <summary>Tenant-scoped KPI, trend, top-usage, and per-key rollup payload for the API Keys dashboard.</summary>
public sealed record ApiKeyDashboardSummaryResponse(
    int Days,
    int TotalKeys,
    int ActiveKeys,
    double ActiveSharePct,
    int NearLimitCount,
    int ExpiredKeys,
    int RevokedKeys,
    long TotalRequestsPeriod,
    long PreviousPeriodRequests,
    double? DeltaPct,
    IReadOnlyList<ApiKeyDailyTrendPoint> DailyTrend,
    IReadOnlyList<ApiKeyTopUsageItem> TopKeys,
    IReadOnlyList<ApiKeyPeriodUsageItem> PerKeyUsage,
    IReadOnlyList<string> NearLimitKeyIds
);

/// <summary>Safe encrypted summary of an API key operational owner or creator.</summary>
public sealed record ApiKeyPrincipalSummary(
    string UserId,
    string DisplayName,
    string? Email,
    string Initials
);

/// <summary>
/// Minimal tenant-scoped owner picker option for Create/Edit flows.
/// Intentionally omits <c>Email</c> to prevent directory email exposure.
/// </summary>
public sealed record ApiKeyOwnerOptionDto(string UserId, string DisplayName, string Initials);

/// <summary>Strictly redacted audit or scope-change timeline event for an API key.</summary>
public sealed record ApiKeyAuditTimelineEntry(
    string EncryptedEventId,
    DateTime OccurredAtUtc,
    string Action,
    string ActorDisplayName,
    string Summary,
    IReadOnlyList<string> ChangedFieldNames
);

/// <summary>Single deterministic security posture control evaluation aligned 1:1 with frontend mapper contract.</summary>
public sealed record ApiKeySecurityPostureCheck(
    string Id,
    string Status,
    int EarnedPoints,
    int Weight,
    object? DetailValue = null
);

/// <summary>Code-localized security posture remediation suggestion.</summary>
public sealed record ApiKeySecurityRecommendation(
    string Code,
    string Severity,
    string ActionTarget
);

/// <summary>Deterministic, FLS-aware security posture assessment for a single API key.</summary>
public sealed record ApiKeySecurityPostureResponse(
    int Score,
    int MaxScore,
    string Grade,
    IReadOnlyList<ApiKeySecurityPostureCheck> Checks,
    IReadOnlyList<ApiKeySecurityRecommendation> Recommendations
);

/// <summary>Full detail-page telemetry, activity, audit timeline, principal metadata, and security posture.</summary>
public sealed record ApiKeyInsightsResponse(
    string KeyId,
    int Days,
    long TotalRequests,
    long PreviousPeriodRequests,
    double? DeltaPct,
    double SuccessRatePct,
    double ErrorRatePct,
    long BlockedHits,
    double AvgLatencyMs,
    int? MonthlyQuota,
    long CurrentMonthHits,
    double QuotaUsedPercent,
    int QuotaResetDay,
    DateTime CycleStartUtc,
    DateTime CycleEndUtc,
    IReadOnlyList<ApiKeyDailyTrendPoint> DailyVolume,
    IReadOnlyList<ApiKeyActivityEntry> RecentActivity,
    IReadOnlyList<ApiKeyAuditTimelineEntry> AuditTimeline,
    ApiKeyPrincipalSummary? Owner,
    ApiKeyPrincipalSummary? Creator,
    ApiKeySecurityPostureResponse SecurityPosture
);

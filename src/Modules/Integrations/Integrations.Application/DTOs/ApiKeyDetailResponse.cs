namespace Integrations.Application.DTOs;

/// <summary>
/// Represents the ApiKeyDetailResponse type.
/// </summary>
public sealed record ApiKeyDetailResponse(
    string Id,
    string Name,
    string Description,
    string Prefix,
    string Scopes,
    DateTime? ExpiresAt,
    DateTime? RevokedAt,
    bool IsActive,
    DateTime CreatedAt,
    // Rate Limiting
    int? RateLimitPerMinute,
    int? BurstAllowancePercent,
    // Quota
    int? MonthlyQuota,
    int QuotaResetDay,
    int AlertThresholdPercent,
    // Usage counters
    long TotalHits,
    long TotalSuccessHits,
    long TotalFailureHits,
    DateTime? LastUsedAt,
    string? LastUsedFromIp,
    // Security
    string? IpWhitelist,
    // Scope change history (last 5)
    IReadOnlyList<ApiKeyScopeChangeEntry> ScopeChanges
);

/// <summary>
/// Represents the ApiKeyScopeChangeEntry type.
/// </summary>
public sealed record ApiKeyScopeChangeEntry(
    string PreviousScopes,
    string NewScopes,
    DateTime ChangedAt,
    string ChangedByUserName
);

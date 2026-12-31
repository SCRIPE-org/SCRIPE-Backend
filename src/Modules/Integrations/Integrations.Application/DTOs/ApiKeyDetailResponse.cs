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
    IReadOnlyList<ApiKeyScopeChangeEntry> ScopeChanges,
    // Flagship metadata, origins, operational steward & alert prefs (additive v1-compatible)
    Integrations.Domain.Entities.ApiKeyEnvironment Environment =
        Integrations.Domain.Entities.ApiKeyEnvironment.Production,
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? AllowedOrigins = null,
    string? OwnerUserId = null,
    string? OwnerName = null,
    string? OwnerEmail = null,
    string? OwnerInitials = null,
    bool NotifyOnExpiry = true,
    bool NotifyOnUnusualActivity = false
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

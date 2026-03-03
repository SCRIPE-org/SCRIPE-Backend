namespace Core.Application.Abstractions;

/// <summary>
/// Dashboard summary response with KPI counts.
/// </summary>
public sealed record DashboardSummaryResponse(
    int TotalAdmins,
    int ActiveAdmins,
    int TotalUsers,
    int ActiveUsers,
    int TotalTenants,
    int ActiveTenants,
    int TotalRoles,
    int LoginsToday,
    int FailedLogins24h,
    // ── Subscription KPIs (from Entitlements via ISubscriptionDashboardProvider) ──
    decimal TotalMrrUsd = 0m,
    int TotalActiveSubscriptions = 0,
    int TrialSubscriptions = 0
);

/// <summary>
/// Response for audit log list items.
/// </summary>
public sealed record AuditLogListResponse(
    Guid Id,
    string EventType,
    string? HttpMethod,
    string? Endpoint,
    string? EntityType,
    string? EntityId,
    string? Username,
    bool IsAdmin,
    string? IpAddress,
    bool IsSuccess,
    string? ErrorMessage,
    DateTime Timestamp,
    Guid? TenantId
);

/// <summary>
/// Detailed audit log response (includes old/new values).
/// </summary>
public sealed record AuditLogDetailResponse(
    Guid Id,
    string EventType,
    string? HttpMethod,
    string? Endpoint,
    string? EntityType,
    string? EntityId,
    string? OldValues,
    string? NewValues,
    string? ChangedProperties,
    string? Username,
    Guid? UserId,
    bool IsAdmin,
    string? IpAddress,
    string? UserAgent,
    string? CorrelationId,
    int? StatusCode,
    long? DurationMs,
    bool IsSuccess,
    string? ErrorMessage,
    DateTime Timestamp,
    string? Metadata,
    Guid? TenantId
);

/// <summary>
/// Admin role expiration alert.
/// </summary>
public sealed record ExpiringRoleAlert(
    string AdminUsername,
    string RoleName,
    DateTime ExpiresAt,
    int DaysRemaining,
    string? TenantName
);

namespace Core.Application.Abstractions;

/// <summary>
/// Dashboard summary response with KPI counts.
/// </summary>
public sealed record DashboardSummaryResponse(
    int TotalUsers,
    int ActiveUsers,
    int TotalCustomerAccounts,
    int ActiveCustomerAccounts,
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
    string Id,
    string EventType,
    string? HttpMethod,
    string? Endpoint,
    string? EntityType,
    string? EntityId,
    string? Username,
    bool IsOperationalUser,
    string? IpAddress,
    bool IsSuccess,
    string? ErrorMessage,
    DateTime Timestamp,
    string? TenantId
);

/// <summary>
/// Detailed audit log response (includes old/new values).
/// </summary>
public sealed record AuditLogDetailResponse(
    string Id,
    string EventType,
    string? HttpMethod,
    string? Endpoint,
    string? EntityType,
    string? EntityId,
    string? OldValues,
    string? NewValues,
    string? ChangedProperties,
    string? Username,
    string? UserId,
    bool IsOperationalUser,
    string? IpAddress,
    string? UserAgent,
    string? CorrelationId,
    int? StatusCode,
    long? DurationMs,
    bool IsSuccess,
    string? ErrorMessage,
    DateTime Timestamp,
    string? Metadata,
    string? TenantId
);

/// <summary>
/// User role expiration alert.
/// </summary>
public sealed record ExpiringRoleAlert(
    string OperationalUsername,
    string RoleName,
    DateTime ExpiresAt,
    int DaysRemaining,
    string? TenantName
);

using Core.Application.Common;
using Core.Domain.Entities;

namespace Core.Application.Abstractions;

/// <summary>
/// Repository for querying audit logs.
/// Supports tenant-scoped, paginated, and aggregated queries
/// for dashboard, audit, security, and analytics features.
/// </summary>
public interface IAuditLogRepository
{
    /// <summary>
    /// Get paginated audit logs with filtering.
    /// </summary>
    Task<PagedResult<AuditLog>> GetPagedAsync(
        AuditLogFilter filter,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a single audit log entry by ID.
    /// </summary>
    Task<AuditLog?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get login activity aggregated per day for chart display.
    /// </summary>
    Task<IReadOnlyList<LoginActivityPoint>> GetLoginActivityAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get security events (failed logins, lockouts, access denied) aggregated.
    /// </summary>
    Task<IReadOnlyList<SecurityEventSummary>> GetSecurityEventsAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 7,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get recent entity change events.
    /// </summary>
    Task<IReadOnlyList<AuditLog>> GetRecentChangesAsync(
        IReadOnlyList<Guid>? tenantIds,
        int limit = 10,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get IPs with the most failed login attempts.
    /// </summary>
    Task<IReadOnlyList<BlockedIPSummary>> GetTopBlockedIPsAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        int limit = 10,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get event type distribution for pie charts.
    /// </summary>
    Task<IReadOnlyList<EventTypeCount>> GetEventTypeDistributionAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get security-relevant audit log entries for a specific user/admin.
    /// Used for the self-service security activity log.
    /// </summary>
    Task<IReadOnlyList<AuditLog>> GetSecurityEventsForUserAsync(
        Guid userId,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default
    );
}

/// <summary>
/// Filter criteria for audit log queries.
/// </summary>
public sealed class AuditLogFilter
{
    public IReadOnlyList<Guid>? TenantIds { get; init; }
    public string? EventType { get; init; }
    public string? Username { get; init; }
    public string? EntityType { get; init; }
    public string? Search { get; init; }
    public string? CorrelationId { get; init; }
    public DateTime? DateFrom { get; init; }
    public DateTime? DateTo { get; init; }
    public bool? IsSuccess { get; init; }
}

/// <summary>
/// Chart data point for login activity over time.
/// </summary>
public sealed record LoginActivityPoint(DateTime Date, int SuccessCount, int FailedCount);

/// <summary>
/// Aggregated security event summary.
/// </summary>
public sealed record SecurityEventSummary(string EventType, int Count, DateTime? LatestOccurrence);

/// <summary>
/// IP address with failed login count.
/// </summary>
public sealed record BlockedIPSummary(
    string IpAddress,
    int FailedCount,
    DateTime LatestAttempt,
    string? LastUsername
);

/// <summary>
/// Event type distribution for charts.
/// </summary>
public sealed record EventTypeCount(string EventType, int Count);

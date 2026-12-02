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
    /// Streams all matching audit logs as an async enumerable — does NOT buffer
    /// results into a list. Use for large data sets (export, ETL, reporting pipelines).
    /// </summary>
    IAsyncEnumerable<AuditLog> StreamAsync(AuditLogFilter filter, CancellationToken ct = default);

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

    /// <summary>
    /// Get security-relevant audit log entries for a specific user/admin with database-level
    /// <paramref name="search"/> and <paramref name="category"/> filtering applied prior to pagination.
    /// </summary>
    Task<IReadOnlyList<AuditLog>> GetSecurityEventsForUserAsync(
        Guid userId,
        int page,
        int pageSize,
        string? search,
        string? category,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get paginated security-relevant audit log entries for a specific user/admin with database-level
    /// search, category, and inclusive UTC timestamp filtering plus accurate total count.
    /// </summary>
    Task<PagedResult<AuditLog>> GetSecurityEventsForUserPagedAsync(
        Guid userId,
        int page,
        int pageSize,
        string? search,
        string? category,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get paginated security-relevant audit log entries for a specific user/admin with database-level
    /// search, category, outcome (<c>ALL</c>, <c>SUCCESS</c>, or <c>FAILURE</c>), and inclusive UTC
    /// timestamp filtering plus accurate total count.
    /// </summary>
    Task<PagedResult<AuditLog>> GetSecurityEventsForUserPagedAsync(
        Guid userId,
        int page,
        int pageSize,
        string? search,
        string? category,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? outcome,
        CancellationToken ct = default
    );

    // â”€â”€ Archival (Gap 1.13) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Moves audit records older than the cutoff to the specified archival tier.
    /// Returns the number of records archived.
    /// </summary>
    Task<int> ArchiveOldRecordsAsync(
        DateTime cutoffDate,
        int targetTier,
        CancellationToken ct = default
    );

    /// <summary>
    /// Permanently deletes archived records beyond the cold retention period.
    /// </summary>
    Task<int> PurgeExpiredArchivesAsync(DateTime cutoffDate, CancellationToken ct = default);

    // â”€â”€ Analytics (Gap 1.12) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Gets hourly activity heatmap data for the specified period.
    /// Returns count of events per hour-of-day per day-of-week.
    /// </summary>
    Task<IReadOnlyList<AuditHeatmapPoint>> GetActivityHeatmapAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets aggregated activity metrics (total events, unique users, most active modules).
    /// </summary>
    Task<AuditAnalyticsSummary> GetAnalyticsSummaryAsync(
        IReadOnlyList<Guid>? tenantIds,
        DateTime from,
        DateTime endDate,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets the top N most active users by audit event count.
    /// </summary>
    Task<IReadOnlyList<TopUserActivity>> GetTopActiveUsersAsync(
        IReadOnlyList<Guid>? tenantIds,
        int days = 30,
        int limit = 10,
        CancellationToken ct = default
    );

    // â”€â”€ Compliance (Gap 1.14) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Generates a compliance report for the specified report type and period.
    /// </summary>
    Task<ComplianceReportData> GetComplianceReportAsync(
        ComplianceReportType reportType,
        IReadOnlyList<Guid>? tenantIds,
        DateTime from,
        DateTime endDate,
        CancellationToken cancellationToken = default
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

    /// <summary>
    /// Restricts results to these entity types. Use instead of <see cref="EntityType"/> when one
    /// logical record's history spans several entity types -- a custom-field definition, for
    /// instance, is audited across CustomField, FieldDefinition, FieldVersion and FieldOption rows.
    /// Applied in addition to <see cref="EntityType"/>, not instead of it, so both may be set.
    /// An EMPTY list is treated as "match nothing", not as "no filter" -- a caller that resolved a
    /// set and found it empty must not silently receive every row.
    /// </summary>
    public IReadOnlyList<string>? EntityTypes { get; init; }

    /// <summary>
    /// Restricts results to these entity ids.
    ///
    /// <para>
    /// <c>AuditLog.EntityId</c> is a plain <c>Guid.ToString()</c> -- see
    /// <c>AuditableEntityInterceptor.GetEntityId</c>, which reflects the Id property and calls
    /// <c>ToString()</c> with no encryption. The column's own doc comment claims an "encrypted
    /// format"; that comment is wrong, and an implementer who believes it will conclude this filter
    /// is impossible. Ids are compared as strings for exactly that reason: the column is a string,
    /// and casting it in SQL would defeat any index on it.
    /// </para>
    ///
    /// An EMPTY list is treated as "match nothing", for the same reason as
    /// <see cref="EntityTypes"/>.
    /// </summary>
    public IReadOnlyList<string>? EntityIds { get; init; }
    public string? Search { get; init; }
    public string? CorrelationId { get; init; }
    public DateTime? DateFrom { get; init; }
    public DateTime? DateTo { get; init; }
    public bool? IsSuccess { get; init; }

    /// <summary>Optional allowlisted column sort key.</summary>
    public string? SortBy { get; init; }

    /// <summary>Optional sort direction (<c>asc</c> or <c>desc</c>).</summary>
    public string? SortDirection { get; init; }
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

// â”€â”€ Analytics DTOs (Gap 1.12) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Heatmap data point: activity count per hour-of-day and day-of-week.
/// </summary>
public sealed record AuditHeatmapPoint(int DayOfWeek, int HourOfDay, int Count);

/// <summary>
/// Aggregated analytics summary for audit dashboard.
/// </summary>
public sealed record AuditAnalyticsSummary(
    long TotalEvents,
    int UniqueUsers,
    int UniqueIPs,
    IReadOnlyList<ModuleActivitySummary> ModuleBreakdown,
    IReadOnlyList<EventTypeCount> EventTypeBreakdown,
    double AvgEventsPerDay
);

/// <summary>Module-level activity counts.</summary>
/// <summary>
/// Represents the ModuleActivitySummary type.
/// </summary>
public sealed record ModuleActivitySummary(string ModuleTag, int EventCount, double Percentage);

/// <summary>Top active user ranking.</summary>
/// <summary>
/// Represents the TopUserActivity type.
/// </summary>
public sealed record TopUserActivity(
    Guid? UserId,
    string Username,
    int EventCount,
    string? MostCommonEventType,
    DateTime LastActiveAt
);

// â”€â”€ Compliance DTOs (Gap 1.14) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Compliance report types matching common regulatory frameworks.
/// </summary>
public enum ComplianceReportType
{
    /// <summary>SOC 2: User access review — who has access to what.</summary>
    AccessReview = 0,

    /// <summary>GDPR: PII access log — who accessed personal data.</summary>
    PIIAccessLog = 1,

    /// <summary>SOC 2 / ISO 27001: Privilege escalation attempts.</summary>
    PrivilegeEscalation = 2,

    /// <summary>GDPR / HIPAA: Data modification trail.</summary>
    DataModification = 3,

    /// <summary>SOC 2: Login session analysis (failed logins, lockouts).</summary>
    LoginSessionAnalysis = 4,
}

/// <summary>
/// Compiled compliance report data.
/// </summary>
public sealed record ComplianceReportData(
    ComplianceReportType ReportType,
    DateTime GeneratedAt,
    DateTime PeriodFrom,
    DateTime PeriodTo,
    string ReportTitle,
    IReadOnlyList<Guid>? TenantScope,
    ComplianceReportSummary Summary,
    IReadOnlyList<ComplianceReportEntry> Entries
);

/// <summary>High-level report summary numbers.</summary>
/// <summary>
/// Represents the ComplianceReportSummary type.
/// </summary>
public sealed record ComplianceReportSummary(
    int TotalEntries,
    int HighRiskEntries,
    int UniqueUsers,
    int UniqueResources,
    string? RiskAssessment
);

/// <summary>Individual compliance report line item.</summary>
/// <summary>
/// Represents the ComplianceReportEntry type.
/// </summary>
public sealed record ComplianceReportEntry(
    DateTime Timestamp,
    string EventType,
    Guid? UserId,
    string? Username,
    string? EntityType,
    string? EntityId,
    string? Action,
    string? Details,
    string? IpAddress,
    string RiskLevel
);

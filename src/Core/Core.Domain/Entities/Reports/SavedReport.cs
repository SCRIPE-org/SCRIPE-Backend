using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities.Reports;

/// <summary>
/// A saved report definition with data source, field selections, filters, and scheduling.
/// Reports are tenant-scoped and can be shared within a tenant.
/// </summary>
public class SavedReport : AuditableEntity<Guid>
{
    /// <summary>
    /// Report display name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Description of what this report shows.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Full report definition as JSON (data source, fields, filters, groupBy, orderBy, chartType).
    /// </summary>
    public string DefinitionJson { get; set; } = "{}";

    /// <summary>
    /// Chart/visualization type for this report.
    /// </summary>
    public ChartType ChartType { get; set; } = ChartType.Table;

    /// <summary>
    /// CRON expression for scheduled execution (null = manual only).
    /// </summary>
    public string? ScheduleCron { get; set; }

    /// <summary>
    /// Whether this report is shared with all admins in the tenant.
    /// </summary>
    public bool IsShared { get; set; } = false;

    /// <summary>
    /// Whether this report is pinned to the dashboard.
    /// </summary>
    public bool IsPinned { get; set; } = false;

    /// <summary>
    /// Timestamp of the last successful execution.
    /// </summary>
    public DateTime? LastRunAt { get; set; }

    /// <summary>
    /// Category for grouping (e.g., "Users", "Revenue", "Security").
    /// </summary>
    public string? Category { get; set; }

    /// <summary>
    /// Tenant that owns this report.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Navigation: execution history.
    /// </summary>
    public virtual ICollection<ReportExecution> Executions { get; set; } = new List<ReportExecution>();
}

using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities.Reports;

/// <summary>
/// Immutable record of a report execution.
/// Tracks who ran it, how long it took, and where the output is stored.
/// </summary>
public class ReportExecution : AuditableEntity<Guid>
{
    /// <summary>
    /// The report that was executed.
    /// </summary>
    public Guid SavedReportId { get; set; }

    /// <summary>
    /// Admin ID who triggered the execution (null for scheduled runs).
    /// </summary>
    public Guid? ExecutedById { get; set; }

    /// <summary>
    /// Display name of the executor.
    /// </summary>
    public string? ExecutedByName { get; set; }

    /// <summary>
    /// Number of data rows returned.
    /// </summary>
    public int RowCount { get; set; }

    /// <summary>
    /// Execution duration in milliseconds.
    /// </summary>
    public int DurationMs { get; set; }

    /// <summary>
    /// Output format of the generated report.
    /// </summary>
    public ReportOutputFormat OutputFormat { get; set; } = ReportOutputFormat.Json;

    /// <summary>
    /// URL/path to the generated output file (null if JSON-only response).
    /// </summary>
    public string? ResultUrl { get; set; }

    /// <summary>
    /// File size of the output in bytes.
    /// </summary>
    public long? ResultSizeBytes { get; set; }

    /// <summary>
    /// Error message if execution failed (null on success).
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Whether this was a scheduled (automated) execution.
    /// </summary>
    public bool IsScheduled { get; set; } = false;

    /// <summary>
    /// Navigation property.
    /// </summary>
    public virtual SavedReport SavedReport { get; set; } = default!;
}

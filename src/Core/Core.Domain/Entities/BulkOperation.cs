using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Tracks an async bulk import or export operation.
/// Progress is broadcast via SignalR for real-time UI updates.
/// </summary>
public class BulkOperation : AuditableEntity<Guid>
{
    /// <summary>
    /// Type of bulk operation (Import or Export).
    /// </summary>
    public BulkOperationType OperationType { get; set; }

    /// <summary>
    /// Target entity type (e.g., "Admin", "Tenant", "User").
    /// </summary>
    public string EntityType { get; set; } = string.Empty;

    /// <summary>
    /// Current status of the operation.
    /// </summary>
    public BulkOperationStatus Status { get; set; } = BulkOperationStatus.Queued;

    /// <summary>
    /// Total rows to process.
    /// </summary>
    public int TotalRows { get; set; }

    /// <summary>
    /// Rows successfully processed so far.
    /// </summary>
    public int ProcessedRows { get; set; }

    /// <summary>
    /// Rows that failed validation or processing.
    /// </summary>
    public int FailedRows { get; set; }

    /// <summary>
    /// Rows that were skipped (duplicates, unchanged).
    /// </summary>
    public int SkippedRows { get; set; }

    /// <summary>
    /// URL/path to the error log file if there were failures.
    /// </summary>
    public string? ErrorLogUrl { get; set; }

    /// <summary>
    /// URL/path to the result file (exported data or import validation report).
    /// </summary>
    public string? ResultFileUrl { get; set; }

    /// <summary>
    /// Original filename uploaded (for import operations).
    /// </summary>
    public string? OriginalFileName { get; set; }

    /// <summary>
    /// File format (csv, xlsx).
    /// </summary>
    public string? FileFormat { get; set; }

    /// <summary>
    /// Timestamp when processing started.
    /// </summary>
    public DateTime? StartedAt { get; set; }

    /// <summary>
    /// Timestamp when processing completed.
    /// </summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>
    /// Admin ID who initiated the operation.
    /// </summary>
    public Guid? InitiatedById { get; set; }

    /// <summary>
    /// Display name of the initiator.
    /// </summary>
    public string? InitiatedByName { get; set; }

    /// <summary>
    /// Tenant context.
    /// </summary>
    public Guid? TenantId { get; set; }
}

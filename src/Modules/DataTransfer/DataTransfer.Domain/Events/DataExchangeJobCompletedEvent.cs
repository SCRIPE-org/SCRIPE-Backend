using Core.Domain.Events;
using DataTransfer.Domain.Enums;

namespace DataTransfer.Domain.Events;

/// <summary>
/// Domain event raised when a Data Exchange import or rollback job transitions to a finished terminal state
/// and persisted atomically to <c>datatransfer.outbox_messages</c> via <see cref="Entities.DataTransferJob"/>.
/// </summary>
/// <param name="JobId">Unique identifier of the completed Data Transfer job.</param>
/// <param name="TenantId">Tenant identifier owning the job, if scoped to a tenant.</param>
/// <param name="Kind">Job execution kind (such as Import or MultiSheetMigration).</param>
/// <param name="EntityKey">Primary target entity key for the job.</param>
/// <param name="IsMultiSheet">Whether the job executed a multi-sheet migration DAG.</param>
/// <param name="Status">Terminal job status when execution finished.</param>
/// <param name="TotalRows">Total data rows observed across the processed artifact.</param>
/// <param name="CommittedRows">Total rows successfully committed.</param>
/// <param name="CreatedRows">Number of rows created by the job.</param>
/// <param name="UpdatedRows">Number of rows updated by the job.</param>
/// <param name="RejectedRows">Number of rows rejected during execution.</param>
/// <param name="CompletedAtUtc">UTC timestamp when execution finished.</param>
public sealed record DataExchangeJobCompletedEvent(
    Guid JobId,
    Guid? TenantId,
    DataTransferJobKind Kind,
    string EntityKey,
    bool IsMultiSheet,
    DataTransferJobStatus Status,
    int TotalRows,
    int CommittedRows,
    int CreatedRows,
    int UpdatedRows,
    int RejectedRows,
    DateTime CompletedAtUtc
) : DomainEvent;

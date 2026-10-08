using Compliance.Domain.Enums;

namespace Compliance.Application.DTOs;

/// <summary>
/// Response model representing a data retention policy and its recent execution history.
/// </summary>
/// <param name="Id">Encrypted unique identifier of the retention policy.</param>
/// <param name="Category">Data category governed by the policy.</param>
/// <param name="RetentionDays">Retention period in days.</param>
/// <param name="MinRetentionDays">Minimum permissible retention period under regulations.</param>
/// <param name="MaxRetentionDays">Maximum permissible retention period under regulations.</param>
/// <param name="ExpiryAction">Action taken on expiry (Delete or Anonymize).</param>
/// <param name="NextEvaluationAt">Scheduled timestamp for the next policy enforcement run.</param>
/// <param name="IsActive">Whether the retention policy is actively enforced.</param>
/// <param name="RecentExecutions">History of recent enforcement executions.</param>
/// <summary>
/// Represents the RetentionPolicyResponse type.
/// </summary>
public record RetentionPolicyResponse(
    string Id,
    RetentionCategory Category,
    int RetentionDays,
    int MinRetentionDays,
    int MaxRetentionDays,
    string ExpiryAction,
    DateTime NextEvaluationAt,
    bool IsActive,
    List<RetentionExecutionResponse> RecentExecutions
);

/// <summary>
/// Request model for updating an existing retention policy.
/// </summary>
/// <param name="RetentionDays">New retention period in days.</param>
/// <param name="ExpiryAction">Action on expiry (Delete or Anonymize).</param>
/// <param name="IsActive">Whether the policy is active.</param>
/// <summary>
/// Represents the UpdateRetentionPolicyRequest type.
/// </summary>
public record UpdateRetentionPolicyRequest(
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
)
{
    /// <summary>Optimistic concurrency row version token.</summary>
    public byte[]? RowVersion { get; set; }
}

/// <summary>
/// Metrics recording an individual execution run of a retention policy.
/// </summary>
/// <param name="Id">Encrypted unique identifier of the execution record.</param>
/// <param name="RecordsProcessed">Total records evaluated.</param>
/// <param name="RecordsAnonymized">Count of records anonymized.</param>
/// <param name="RecordsDeleted">Count of records purged.</param>
/// <param name="IsSuccessful">Whether the execution completed without errors.</param>
/// <param name="ErrorMessage">Error details if the execution failed.</param>
/// <param name="StartedAt">Timestamp when execution began.</param>
/// <param name="CompletedAt">Timestamp when execution finished.</param>
/// <summary>
/// Represents the RetentionExecutionResponse type.
/// </summary>
public record RetentionExecutionResponse(
    string Id,
    int RecordsProcessed,
    int RecordsAnonymized,
    int RecordsDeleted,
    bool IsSuccessful,
    string? ErrorMessage,
    DateTime StartedAt,
    DateTime? CompletedAt
);

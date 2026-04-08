namespace Core.Domain.Enums;

/// <summary>
/// Type of bulk operation.
/// </summary>
public enum BulkOperationType
{
    Import = 0,
    Export = 1
}

/// <summary>
/// Lifecycle status of a bulk operation.
/// </summary>
public enum BulkOperationStatus
{
    Queued = 0,
    Processing = 1,
    Completed = 2,
    CompletedWithErrors = 3,
    Failed = 4,
    Cancelled = 5
}

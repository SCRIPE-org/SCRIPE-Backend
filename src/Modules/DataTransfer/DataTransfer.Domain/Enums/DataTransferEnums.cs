namespace DataTransfer.Domain.Enums;

/// <summary>
/// Kind of asynchronous or synchronous data exchange job.
/// </summary>
public enum DataTransferJobKind
{
    Import = 1,
    Export = 2,
    MultiSheetMigration = 3,
}

/// <summary>
/// Execution lifecycle status for a <see cref="Entities.DataTransferJob"/>.
/// </summary>
public enum DataTransferJobStatus
{
    Queued = 1,
    Running = 2,
    Completed = 3,
    CompletedWithErrors = 4,
    Failed = 5,
    Cancelled = 6,
}

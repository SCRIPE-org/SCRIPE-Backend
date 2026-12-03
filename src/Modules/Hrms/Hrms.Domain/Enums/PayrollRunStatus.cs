namespace Hrms.Domain.Enums;

/// <summary>
/// Execution and review status of a payroll run.
/// </summary>
public enum PayrollRunStatus
{
    Draft = 1,
    NeedsReview = 2,
    ReadyForApproval = 3,
    Finalized = 4,
}

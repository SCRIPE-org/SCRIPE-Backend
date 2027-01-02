namespace Hrms.Domain.Enums;

/// <summary>Workflow status of a daily-wage payable attendance entry.</summary>
public enum DailyWageEntryStatus
{
    Draft = 0,
    Submitted = 1,
    Approved = 2,
    Rejected = 3,
    PaidInPayroll = 4,
}

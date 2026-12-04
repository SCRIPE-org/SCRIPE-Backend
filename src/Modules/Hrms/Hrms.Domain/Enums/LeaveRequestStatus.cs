namespace Hrms.Domain.Enums;

/// <summary>
/// Lifecycle status of an employee leave request.
/// </summary>
public enum LeaveRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Cancelled = 3,
}

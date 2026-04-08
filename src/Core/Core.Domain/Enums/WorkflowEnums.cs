namespace Core.Domain.Enums;

/// <summary>
/// Types of steps in a workflow definition.
/// </summary>
public enum WorkflowStepType
{
    /// <summary>Requires human approval before proceeding.</summary>
    Approval = 0,

    /// <summary>Evaluates a condition to determine the next step.</summary>
    Condition = 1,

    /// <summary>Executes an automated action (send email, call API, etc.).</summary>
    Action = 2,

    /// <summary>Sends a notification to specified recipients.</summary>
    Notification = 3,

    /// <summary>Pauses the workflow for a specified duration.</summary>
    Delay = 4,

    /// <summary>Splits execution into parallel branches.</summary>
    Parallel = 5,

    /// <summary>Fork point — creates multiple execution paths.</summary>
    Fork = 6,

    /// <summary>Join point — waits for all parallel branches to complete.</summary>
    Join = 7,

    /// <summary>Calls an integration connector.</summary>
    Integration = 8,

    /// <summary>Updates a domain entity field value.</summary>
    EntityUpdate = 9
}

/// <summary>
/// Lifecycle status of a workflow instance.
/// </summary>
public enum WorkflowStatus
{
    Pending = 0,
    Running = 1,
    WaitingForApproval = 2,
    Paused = 3,
    Completed = 4,
    Failed = 5,
    Cancelled = 6,
    TimedOut = 7
}

/// <summary>
/// Decision made on an approval step.
/// </summary>
public enum ApprovalDecision
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Escalated = 3,
    AutoApproved = 4,
    AutoRejected = 5
}

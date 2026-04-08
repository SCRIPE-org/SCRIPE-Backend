using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities.Workflows;

/// <summary>
/// Records an approval decision on a workflow step.
/// Each approval step may have multiple approvers in sequence or parallel.
/// </summary>
public class WorkflowApproval : AuditableEntity<Guid>
{
    /// <summary>
    /// The workflow instance this approval belongs to.
    /// </summary>
    public Guid WorkflowInstanceId { get; set; }

    /// <summary>
    /// Index of the step that requires approval.
    /// </summary>
    public int StepIndex { get; set; }

    /// <summary>
    /// Admin ID who made the decision (null if pending or auto-decided).
    /// </summary>
    public Guid? ApproverId { get; set; }

    /// <summary>
    /// Display name of the approver.
    /// </summary>
    public string? ApproverName { get; set; }

    /// <summary>
    /// The approval decision.
    /// </summary>
    public ApprovalDecision Decision { get; set; } = ApprovalDecision.Pending;

    /// <summary>
    /// Free-text comment from the approver.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    /// Timestamp when the decision was made.
    /// </summary>
    public DateTime? DecidedAt { get; set; }

    /// <summary>
    /// Deadline for this approval (after which it may auto-escalate or auto-reject).
    /// </summary>
    public DateTime? DeadlineAt { get; set; }

    /// <summary>
    /// Navigation property.
    /// </summary>
    public virtual WorkflowInstance WorkflowInstance { get; set; } = default!;
}

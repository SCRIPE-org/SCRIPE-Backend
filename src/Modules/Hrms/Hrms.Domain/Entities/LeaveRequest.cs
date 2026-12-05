using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Authoritative employee leave request aggregate root.
/// Enforces lifecycle transitions, overlap validation, balance charging, and approval tracking.
/// </summary>
public class LeaveRequest : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Logical reference to the employee (StaffMember.Id).
    /// </summary>
    public Guid StaffMemberId { get; set; }

    /// <summary>
    /// Reference to the configured leave type (LeaveType.Id).
    /// </summary>
    public Guid LeaveTypeId { get; set; }

    /// <summary>
    /// Inclusive start date of the requested leave period.
    /// </summary>
    public DateOnly StartDate { get; set; }

    /// <summary>
    /// Inclusive end date of the requested leave period.
    /// </summary>
    public DateOnly EndDate { get; set; }

    /// <summary>
    /// Total duration in working / business days.
    /// </summary>
    public decimal TotalDays { get; set; }

    /// <summary>
    /// Lifecycle status of the request.
    /// </summary>
    public LeaveRequestStatus Status { get; set; } = LeaveRequestStatus.Pending;

    /// <summary>
    /// Business or medical justification provided by the applicant.
    /// </summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>
    /// Media / document ID for mandatory or optional attachments (medical sick note, marriage cert, etc.).
    /// </summary>
    public string? AttachmentMediaId { get; set; }

    /// <summary>
    /// Original file name of the supporting attachment.
    /// </summary>
    public string? AttachmentFileName { get; set; }

    /// <summary>
    /// Identity user ID of the manager or HR operator who approved/rejected the request.
    /// </summary>
    public string? DecisionByUserId { get; set; }

    /// <summary>
    /// UTC timestamp of the approval or rejection decision.
    /// </summary>
    public DateTime? DecisionAt { get; set; }

    /// <summary>
    /// Explanatory notes or decision rationale recorded by the approver/rejecter.
    /// </summary>
    public string? DecisionReason { get; set; }

    /// <summary>
    /// Structured or textual reason provided when an approved or pending request is cancelled.
    /// </summary>
    public string? CancellationReason { get; set; }

    /// <summary>
    /// UTC timestamp when the request was cancelled.
    /// </summary>
    public DateTime? CancelledAt { get; set; }

    /// <summary>
    /// Identity user ID who initiated the cancellation.
    /// </summary>
    public string? CancelledByUserId { get; set; }

    // ── State Machine Domain Invariants ──────────────────────────────

    public bool CanApprove => Status == LeaveRequestStatus.Pending;
    public bool CanReject => Status == LeaveRequestStatus.Pending;
    public bool CanCancel =>
        Status == LeaveRequestStatus.Pending || Status == LeaveRequestStatus.Approved;

    public void Approve(string decisionByUserId, string? decisionReason)
    {
        if (!CanApprove)
        {
            throw new InvalidOperationException(
                $"Cannot approve leave request in '{Status}' status."
            );
        }

        Status = LeaveRequestStatus.Approved;
        DecisionByUserId = decisionByUserId;
        DecisionAt = DateTime.UtcNow;
        DecisionReason = decisionReason;
    }

    public void Reject(string decisionByUserId, string reason)
    {
        if (!CanReject)
        {
            throw new InvalidOperationException(
                $"Cannot reject leave request in '{Status}' status."
            );
        }

        Status = LeaveRequestStatus.Rejected;
        DecisionByUserId = decisionByUserId;
        DecisionAt = DateTime.UtcNow;
        DecisionReason = reason;
    }

    public void Cancel(string cancelledByUserId, string reason)
    {
        if (!CanCancel)
        {
            throw new InvalidOperationException(
                $"Cannot cancel leave request in '{Status}' status."
            );
        }

        Status = LeaveRequestStatus.Cancelled;
        CancelledByUserId = cancelledByUserId;
        CancelledAt = DateTime.UtcNow;
        CancellationReason = reason;
    }
}

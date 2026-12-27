using Marketplace.Domain.Enums;

namespace Marketplace.Domain.Entities;

/// <summary>
/// Represents a user review task assigned to evaluate an app submission.
/// Tracks the assigned reviewer, current review status, and feedback provided
/// to the developer during the review process.
/// </summary>
public class AppReviewTask : AuditableEntity<Guid>
{
    /// <summary>Foreign key to the submission being reviewed.</summary>
    public Guid AppSubmissionId { get; set; }

    /// <summary>Operational user ID assigned to review this submission (null = unassigned).</summary>
    public Guid? AssignedToUserId { get; set; }

    /// <summary>Current status of the review task (Pending, InProgress, Approved, Rejected, Escalated).</summary>
    public ReviewTaskStatus Status { get; set; }

    /// <summary>Reviewer's feedback message sent to the developer.</summary>
    public string Feedback { get; set; } = string.Empty;

    // ── Navigation Properties ──

    /// <summary>The app submission being evaluated by this review task.</summary>
    public virtual AppSubmission AppSubmission { get; set; } = default!;
}

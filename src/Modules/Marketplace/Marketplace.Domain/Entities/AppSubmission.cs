using Marketplace.Domain.Enums;

namespace Marketplace.Domain.Entities;

/// <summary>
/// Represents a version submission of an app listing for marketplace review.
/// Each submission goes through a lifecycle: Submitted → InAutomatedScan → InManualReview → Approved/Rejected.
/// Only approved submissions result in the listing being published.
/// </summary>
public class AppSubmission : AuditableEntity<Guid>
{
    /// <summary>Foreign key to the app listing this submission belongs to.</summary>
    public Guid AppListingId { get; set; }

    /// <summary>Foreign key to the specific plugin version being submitted for review.</summary>
    public Guid PluginVersionId { get; set; }

    /// <summary>Current status in the review pipeline (Submitted, InAutomatedScan, etc.).</summary>
    public SubmissionStatus Status { get; set; }

    /// <summary>UTC timestamp when the developer submitted this version for review.</summary>
    public DateTime SubmittedAt { get; set; }

    /// <summary>UTC timestamp when an admin completed the review (null if still pending).</summary>
    public DateTime? ReviewedAt { get; set; }

    // ── Navigation Properties ──

    /// <summary>The app listing this submission is for.</summary>
    public virtual AppListing AppListing { get; set; } = default!;

    /// <summary>The admin review task assigned to evaluate this submission.</summary>
    public virtual AppReviewTask? ReviewTask { get; set; }
}

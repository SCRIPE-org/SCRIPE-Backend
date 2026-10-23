namespace Marketplace.Domain.Entities;

/// <summary>
/// Represents a developer's reply to a user review on their app listing.
/// Each review can have at most one reply from the developer.
/// </summary>
public class AppReviewReply : AuditableEntity<Guid>
{
    /// <summary>Foreign key to the review being replied to.</summary>
    public Guid AppReviewId { get; set; }

    /// <summary>Text content of the developer's response.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string Content { get; set; } = string.Empty;

    // ── Navigation Properties ──

    /// <summary>The user review this reply is responding to.</summary>
    public virtual AppReview AppReview { get; set; } = default!;
}

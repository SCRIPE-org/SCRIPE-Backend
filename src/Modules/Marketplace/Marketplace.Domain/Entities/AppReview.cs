using Core.Domain.Abstractions;

namespace Marketplace.Domain.Entities;

/// <summary>
/// Represents a user-submitted rating and review for an app listing.
/// Each tenant user can leave one review per app. Reviews include a 1–5 star
/// rating and optional text content. Developers can reply via <see cref="AppReviewReply"/>.
/// </summary>
public class AppReview : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Foreign key to the app listing being reviewed.</summary>
    public Guid AppListingId { get; set; }

    /// <summary>Tenant that the reviewing user belongs to.</summary>
    public Guid TenantId { get; set; }

    Guid? ITenantAwareEntity.TenantId
    {
        get => TenantId;
        set =>
            TenantId =
                value is { } tenantId && tenantId != Guid.Empty
                    ? tenantId
                    : throw new ArgumentException(
                        "AppReview TenantId must be a non-empty GUID.",
                        nameof(value)
                    );
    }

    /// <summary>User who authored this review.</summary>
    public Guid UserId { get; set; }

    /// <summary>Star rating from 1 (worst) to 5 (best).</summary>
    public int Rating { get; set; }

    /// <summary>Headline/title of the review (e.g., "Great plugin!").</summary>
    [AuditRedacted]
    public string Title { get; set; } = string.Empty;

    /// <summary>Detailed review text body.</summary>
    [AuditRedacted]
    public string Content { get; set; } = string.Empty;

    // ── Navigation Properties ──

    /// <summary>The app listing this review is for.</summary>
    public virtual AppListing AppListing { get; set; } = default!;

    /// <summary>Optional developer reply to this review (one reply per review).</summary>
    public virtual AppReviewReply? Reply { get; set; }
}

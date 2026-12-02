namespace Marketplace.Domain.Entities;

/// <summary>
/// Represents an application listing in the marketplace storefront.
/// This is the central entity of the Marketplace module — it connects
/// a Plugin to its commercial presence including pricing, reviews,
/// screenshots, and install metrics.
/// </summary>
public class AppListing : AuditableEntity<Guid>
{
    /// <summary>Foreign key to the Plugin module's PluginDefinition that this listing represents.</summary>
    public Guid PluginId { get; set; }

    /// <summary>Foreign key to the developer who published this listing.</summary>
    public Guid DeveloperProfileId { get; set; }

    /// <summary>Display name of the application in the storefront.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Short tagline displayed below the app name (max 300 chars).</summary>
    public string Tagline { get; set; } = string.Empty;

    /// <summary>Full rich-text description of the app's features and capabilities.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>URL to the app's icon image displayed in the catalog grid.</summary>
    public string IconUrl { get; set; } = string.Empty;

    /// <summary>Semantic version string of the currently listed version (e.g., "1.2.0").</summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>Whether this listing is visible in the public storefront.</summary>
    public bool IsPublished { get; set; }

    /// <summary>Whether this listing is promoted in the featured/hero section.</summary>
    public bool IsFeatured { get; set; }

    /// <summary>Reason provided when the listing was withdrawn (null if still active).</summary>
    public string? WithdrawalReason { get; set; }

    /// <summary>Denormalized average rating (1.0–5.0), recalculated on each review change.</summary>
    public decimal AverageRating { get; set; }

    /// <summary>Denormalized total number of user reviews.</summary>
    public int ReviewCount { get; set; }

    /// <summary>Cumulative number of installations across all tenants.</summary>
    public int TotalInstalls { get; set; }

    /// <summary>Number of tenants currently using (not uninstalled) this app.</summary>
    public int ActiveInstalls { get; set; }

    // ── Navigation Properties ──

    /// <summary>The developer who owns this listing.</summary>
    public virtual DeveloperProfile DeveloperProfile { get; set; } = default!;

    /// <summary>Pricing configuration for this listing (null if pricing not yet set).</summary>
    public virtual AppPricing? Pricing { get; set; }

    /// <summary>Many-to-many category assignments via the join entity.</summary>
    public virtual ICollection<AppCategoryMapping> CategoryMappings { get; set; } =
        new List<AppCategoryMapping>();

    /// <summary>Gallery screenshots for this listing's detail page.</summary>
    public virtual ICollection<AppScreenshot> Screenshots { get; set; } = new List<AppScreenshot>();

    /// <summary>User reviews and ratings for this listing.</summary>
    public virtual ICollection<AppReview> Reviews { get; set; } = new List<AppReview>();

    /// <summary>Submission history (each version submitted for review).</summary>
    public virtual ICollection<AppSubmission> Submissions { get; set; } = new List<AppSubmission>();

    /// <summary>Purchase records for tenants that bought/installed this app.</summary>
    public virtual ICollection<AppPurchase> Purchases { get; set; } = new List<AppPurchase>();

    /// <summary>Daily install count snapshots for analytics dashboards.</summary>
    public virtual ICollection<AppInstallCount> InstallCounts { get; set; } =
        new List<AppInstallCount>();
}

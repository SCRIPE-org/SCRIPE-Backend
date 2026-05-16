namespace Marketplace.Domain.Entities;

/// <summary>
/// Represents a screenshot image for an app listing's detail page.
/// Screenshots are ordered by <see cref="SortOrder"/> and displayed
/// in a carousel on the storefront.
/// </summary>
public class AppScreenshot : AuditableEntity<Guid>
{
    /// <summary>Foreign key to the app listing this screenshot belongs to.</summary>
    public Guid AppListingId { get; set; }

    /// <summary>URL to the screenshot image file.</summary>
    public string ImageUrl { get; set; } = string.Empty;

    /// <summary>Alt-text / caption displayed below the screenshot.</summary>
    public string Caption { get; set; } = string.Empty;

    /// <summary>Display order in the screenshot carousel (lower = first).</summary>
    public int SortOrder { get; set; }

    // ── Navigation Properties ──

    /// <summary>The app listing this screenshot belongs to.</summary>
    public virtual AppListing AppListing { get; set; } = default!;
}

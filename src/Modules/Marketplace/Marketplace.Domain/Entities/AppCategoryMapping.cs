namespace Marketplace.Domain.Entities;

/// <summary>
/// Join entity implementing the many-to-many relationship between
/// <see cref="AppListing"/> and <see cref="AppCategory"/>.
/// An app can belong to multiple categories, and a category can contain multiple apps.
/// </summary>
public class AppCategoryMapping : AuditableEntity<Guid>
{
    /// <summary>Foreign key to the app listing.</summary>
    public Guid AppListingId { get; set; }

    /// <summary>Foreign key to the category.</summary>
    public Guid AppCategoryId { get; set; }

    // ── Navigation Properties ──

    /// <summary>The app listing in this mapping.</summary>
    public virtual AppListing AppListing { get; set; } = default!;

    /// <summary>The category in this mapping.</summary>
    public virtual AppCategory AppCategory { get; set; } = default!;
}

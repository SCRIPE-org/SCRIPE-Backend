namespace Marketplace.Domain.Entities;

/// <summary>
/// Represents a marketplace category used to organize app listings
/// (e.g., "Productivity", "Analytics", "Communication"). Supports
/// bilingual names (EN/AR) and a URL-safe slug for routing.
/// </summary>
public class AppCategory : AuditableEntity<Guid>
{
    /// <summary>Category name in English.</summary>
    public string NameEn { get; set; } = string.Empty;

    /// <summary>Category name in Arabic.</summary>
    public string NameAr { get; set; } = string.Empty;

    /// <summary>URL-safe slug used in storefront routes (e.g., "productivity").</summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>Icon identifier or CSS class for the category badge.</summary>
    public string Icon { get; set; } = string.Empty;

    /// <summary>Short description of what this category covers.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Display order in the category navigation (lower = first).</summary>
    public int SortOrder { get; set; }

    // ── Navigation Properties ──

    /// <summary>Join entities linking this category to its app listings.</summary>
    public virtual ICollection<AppCategoryMapping> CategoryMappings { get; set; } =
        new List<AppCategoryMapping>();
}

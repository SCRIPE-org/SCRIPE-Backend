using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Static reference table of all pages in the application.
/// Used for the menu form page picker (href selection).
/// Seeded by migrations and updated as new pages are added.
/// </summary>
public class PageDefinition : AuditableEntity<Guid>
{
    /// <summary>
    /// Route path, e.g., "/dashboard", "/settings/menus".
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string Href { get; set; } = null!;

    /// <summary>
    /// English display label for the page picker.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string LabelEn { get; set; } = null!;

    /// <summary>
    /// Arabic display label for the page picker.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string LabelAr { get; set; } = null!;

    /// <summary>
    /// Permission resource associated with this page.
    /// </summary>
    [MaxLength(100)]
    public string? Resource { get; set; }

    /// <summary>
    /// Lucide icon name for display.
    /// </summary>
    [MaxLength(100)]
    public string? Icon { get; set; }

    /// <summary>
    /// Display order in the page picker.
    /// </summary>
    public int Order { get; set; }
}

using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Append-only log of theme applications.
/// Tracks which themes are applied by which tenants for analytics and audit purposes.
/// </summary>
public class ThemeApplyLog : AuditableEntity<Guid>
{
    /// <summary>
    /// The tenant that applied the theme.
    /// </summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// The admin who applied the theme.
    /// </summary>
    public Guid AdminId { get; set; }

    /// <summary>
    /// The theme that was applied.
    /// </summary>
    public Guid LoginThemeId { get; set; }

    /// <summary>
    /// Slug of the theme at time of application (denormalized for analytics).
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string ThemeSlug { get; set; } = null!;

    /// <summary>
    /// When the theme was applied to the tenant's draft.
    /// </summary>
    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// The theme slug that was previously active (null if no previous theme).
    /// </summary>
    [MaxLength(100)]
    public string? PreviousThemeSlug { get; set; }

    /// <summary>
    /// Whether the applied theme was subsequently published (not just drafted).
    /// Updated asynchronously when the tenant publishes.
    /// </summary>
    public bool WasPublished { get; set; }

    /// <summary>
    /// Whether the theme was applied using merge mode (true) or full replace (false).
    /// </summary>
    public bool MergeMode { get; set; }

    // Navigation
    /// <summary>Navigation property to the tenant that applied the theme.</summary>
    public virtual Tenant? Tenant { get; set; }

    /// <summary>Navigation property to the administrator who applied the theme.</summary>
    public virtual Admin? Admin { get; set; }

    /// <summary>Navigation property to the applied login theme.</summary>
    public virtual LoginTheme? LoginTheme { get; set; }
}

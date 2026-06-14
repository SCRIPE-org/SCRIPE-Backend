using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A customer logo rendered in the social-proof strip on the signup welcome screen.
///
/// Backend-seeded and data-driven so the logo wall can be curated without code changes.
/// Seeded with placeholder wordmark SVGs (served from the frontend under /seed/logos/)
/// so testers see the production look now; real customer logos replace them later.
/// </summary>
public class SignupCustomerLogo : AuditableEntity<Guid>
{
    /// <summary>Stable unique slug used for idempotent upsert, e.g. "meridian", "atlas".</summary>
    [Required]
    [MaxLength(100)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Customer display name, e.g. "Meridian Health Group".</summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>URL to the logo asset (e.g. "/seed/logos/meridian.svg").</summary>
    [Required]
    [MaxLength(500)]
    public string AssetUrl { get; set; } = string.Empty;

    /// <summary>Display order within the logo strip. Lower values appear first.</summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// If true, this logo is system-seeded and is treated as protected from user deletion.
    /// </summary>
    public bool IsSystem { get; set; }

    /// <summary>
    /// Whether this logo represents a real customer (vs. a seeded preview placeholder).
    /// When the welcome endpoint runs in "Live" mode only logos with IsRealData=true are
    /// returned; in "Seeded" mode (dev default) all active logos are returned.
    /// </summary>
    public bool IsRealData { get; set; }
}

using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A compliance / award / metric trust badge rendered on the signup welcome screen
/// (e.g. "SOC 2 Type II", "ISO 27001", "GDPR", "HIPAA").
///
/// Backend-seeded and data-driven so the trust row can be curated without code changes.
/// Bilingual labels; an optional Lucide icon key and/or an asset URL drive the visual.
/// </summary>
public class SignupTrustMark : AuditableEntity<Guid>
{
    /// <summary>Stable unique slug used for idempotent upsert, e.g. "soc2", "iso27001".</summary>
    [Required]
    [MaxLength(100)]
    public string Key { get; set; } = string.Empty;

    /// <summary>What kind of trust mark this is — drives grouping / styling on the client.</summary>
    public TrustMarkKind Kind { get; set; } = TrustMarkKind.Compliance;

    /// <summary>Display label (English), e.g. "SOC 2 Type II".</summary>
    [Required]
    [MaxLength(200)]
    public string LabelEn { get; set; } = string.Empty;

    /// <summary>Display label (Arabic).</summary>
    [Required]
    [MaxLength(200)]
    public string LabelAr { get; set; } = string.Empty;

    /// <summary>
    /// Optional Lucide icon name (e.g. "shield-check", "lock"). Nullable.
    /// See: https://lucide.dev/icons/
    /// </summary>
    [MaxLength(100)]
    public string? IconKey { get; set; }

    /// <summary>Optional URL to a badge asset (overrides the icon when present). Nullable.</summary>
    [MaxLength(500)]
    public string? AssetUrl { get; set; }

    /// <summary>Display order within the trust row. Lower values appear first.</summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// If true, this mark is system-seeded and is treated as protected from user deletion.
    /// </summary>
    public bool IsSystem { get; set; }

    /// <summary>
    /// Whether this mark represents real, verified data (vs. a seeded preview placeholder).
    /// When the welcome endpoint runs in "Live" mode only marks with IsRealData=true are
    /// returned; in "Seeded" mode (dev default) all active marks are returned.
    /// </summary>
    public bool IsRealData { get; set; }
}

/// <summary>
/// Categorises a <see cref="SignupTrustMark"/>.
/// </summary>
public enum TrustMarkKind
{
    /// <summary>A compliance certification or standard (SOC 2, ISO 27001, GDPR, HIPAA…).</summary>
    Compliance = 0,

    /// <summary>An award or recognition badge.</summary>
    Award = 1,

    /// <summary>A headline metric (uptime, customers, etc.).</summary>
    Metric = 2,
}

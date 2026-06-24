using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Junction table binding an Edition to a Feature with a specific value override.
/// Example: Edition "Pro" → Feature "Identity.MaxAdmins" → Value "25".
/// </summary>
public class EditionFeature : AuditableEntity<Guid>
{
    public Guid EditionId { get; set; }
    public Guid FeatureId { get; set; }

    /// <summary>String-encoded value, interpreted according to Feature.ValueType.</summary>
    [Required]
    [MaxLength(500)]
    public string Value { get; set; } = null!;

    /// <summary>
    /// Optional per-edition display label override (English).
    /// When set, plan cards and comparison tables show this text instead of the raw feature name + value.
    /// E.g., instead of "Max Admins: 25", show "Up to 25 Admins".
    /// When null, falls back to Feature.DisplayNameEn + formatted value.
    /// </summary>
    [MaxLength(500)]
    public string? DisplayLabelEn { get; set; }

    /// <summary>
    /// Optional per-edition display label override (Arabic).
    /// Same behavior as DisplayLabelEn but for Arabic localization.
    /// </summary>
    [MaxLength(500)]
    public string? DisplayLabelAr { get; set; }

    /// <summary>
    /// When true, this feature appears in the plan card's "top features" highlight list.
    /// When false, it only appears in the full comparison table.
    /// Controlled via seeding or admin UI to curate what customers see first.
    /// </summary>
    public bool IsHighlight { get; set; }

    /// <summary>
    /// Sort order for highlighted features on plan cards (lower = higher priority).
    /// Only meaningful when IsHighlight=true. Features with lower values appear first.
    /// </summary>
    public int HighlightOrder { get; set; }

    // ── Navigation ──
    public virtual Edition Edition { get; set; } = null!;
    public virtual Feature Feature { get; set; } = null!;
}

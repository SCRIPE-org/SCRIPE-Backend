using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A declarative rule that matches user answer patterns during signup and recommends
/// an edition with a score bonus and localized reason text.
/// Rules are evaluated in Priority order; the highest-scoring match wins.
/// </summary>
public class RecommendationRule : AuditableEntity<Guid>
{
    /// <summary>
    /// Stable slug used for seeding and upsert operations (e.g. "base-solo-free", "team-compliance-ultra").
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Scopes this rule to a specific edition category.
    /// Null means the rule applies across all categories.
    /// </summary>
    public Guid? EditionCategoryId { get; set; }

    /// <summary>
    /// JSON predicate bag matched against signup answers.
    /// Single value: {"team_size":"solo"}
    /// Multi-value (any match): {"priorities":["compliance","security"]}
    /// </summary>
    [Required]
    [MaxLength(4000)]
    public string ConditionJson { get; set; } = string.Empty;

    /// <summary>
    /// Target tier level when no specific edition is pinned.
    /// 0 = Free, 1 = Pro, 2 = Ultra, 3 = Enterprise.
    /// Null = use RecommendedEditionId instead.
    /// </summary>
    public int? RecommendedTierLevel { get; set; }

    /// <summary>
    /// Pin recommendation to a specific edition.
    /// Takes precedence over RecommendedTierLevel when both are set.
    /// </summary>
    public Guid? RecommendedEditionId { get; set; }

    /// <summary>
    /// Score added to the candidate edition when this rule matches.
    /// Higher totals surface the edition higher in the recommendation list.
    /// </summary>
    public int ScoreBonus { get; set; }

    /// <summary>
    /// English explanation shown to the user explaining why this edition was recommended.
    /// </summary>
    [Required]
    [MaxLength(1000)]
    public string ReasonEn { get; set; } = string.Empty;

    /// <summary>
    /// Arabic explanation shown to the user explaining why this edition was recommended.
    /// </summary>
    [Required]
    [MaxLength(1000)]
    public string ReasonAr { get; set; } = string.Empty;

    /// <summary>
    /// Tie-break evaluation order. Lower values are evaluated first.
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// If true, this rule is system-seeded and is protected from deletion in the admin UI.
    /// </summary>
    public bool IsSystem { get; set; }

    // ── Navigation ──

    /// <summary>
    /// Optional navigation to the scoped edition category.
    /// </summary>
    public virtual EditionCategory? EditionCategory { get; set; }

    /// <summary>
    /// Optional navigation to the pinned recommended edition.
    /// </summary>
    public virtual Edition? RecommendedEdition { get; set; }
}

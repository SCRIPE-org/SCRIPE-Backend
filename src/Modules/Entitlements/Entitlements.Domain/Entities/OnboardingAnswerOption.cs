using System.ComponentModel.DataAnnotations;

// FENCE: Future Onboarding
namespace Entitlements.Domain.Entities;

/// <summary>
/// Represents a selectable answer option for an OnboardingQuestion.
/// Each option carries a stable value slug, bilingual labels, an optional icon,
/// and a signal weight that feeds into the Intelligence Engine recommendation scoring.
/// </summary>
public class OnboardingAnswerOption : AuditableEntity<Guid>
{
    /// <summary>
    /// FK to the parent OnboardingQuestion.
    /// </summary>
    public Guid OnboardingQuestionId { get; set; }

    /// <summary>
    /// Stable slug value used in scoring and branching logic, e.g. "solo", "2-10", "compliance".
    /// Must be unique within the same question.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Primary display label in English (e.g. "Just me", "2–10 people").
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string LabelEn { get; set; } = string.Empty;

    /// <summary>
    /// Primary display label in Arabic.
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string LabelAr { get; set; } = string.Empty;

    /// <summary>
    /// Optional secondary/descriptive label in English shown beneath the main label.
    /// </summary>
    [MaxLength(500)]
    public string? SublabelEn { get; set; }

    /// <summary>
    /// Optional secondary/descriptive label in Arabic shown beneath the main label.
    /// </summary>
    [MaxLength(500)]
    public string? SublabelAr { get; set; }

    /// <summary>
    /// Lucide icon name to display alongside this option (e.g. "user", "users", "building-2").
    /// See: https://lucide.dev/icons/
    /// </summary>
    [MaxLength(100)]
    public string? IconKey { get; set; }

    /// <summary>
    /// Display order within the question's option list. Lower values appear first.
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// Integer weight contributed to the Intelligence Engine's edition recommendation score
    /// when this option is selected. Default 0 (neutral). Positive values push toward a
    /// specific edition; negative values de-prioritise it.
    /// </summary>
    public int SignalWeight { get; set; } = 0;

    /// <summary>
    /// Integer boost applied to this option's ranking when its visibility conditions are
    /// satisfied (e.g. scale-relevant priorities rank higher). Default 0 (neutral).
    /// </summary>
    public int RelevanceBoost { get; set; } = 0;

    // ── Navigation ──

    /// <summary>
    /// Navigation property back to the parent question.
    /// </summary>
    public virtual OnboardingQuestion Question { get; set; } = null!;

    /// <summary>
    /// Option-level visibility conditions. When present, the option is shown/hidden client-side
    /// based on the answers given to the questions referenced by these conditions.
    /// Empty = always visible (no condition).
    /// </summary>
    public virtual ICollection<OnboardingAnswerOptionCondition> Conditions { get; set; } =
        new List<OnboardingAnswerOptionCondition>();
}

using System.ComponentModel.DataAnnotations;

// FENCE: Future Onboarding
namespace Entitlements.Domain.Entities;

/// <summary>
/// Represents a single question in the signup Intelligence Engine onboarding flow.
/// Questions can be global (shown to all users) or scoped to a specific EditionCategory.
/// Supports SingleSelect and MultiSelect answer types with optional branching logic.
/// </summary>
public class OnboardingQuestion : AuditableEntity<Guid>
{
    /// <summary>
    /// Stable slug key used in code and seeding, e.g. "team_size", "erp_priorities".
    /// Must be unique across all questions.
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// Optional FK to EditionCategory. Null = global (asked to all users regardless of category).
    /// Non-null = only shown when the user has selected that category.
    /// </summary>
    public Guid? EditionCategoryId { get; set; }

    /// <summary>
    /// How the user answers this question — single choice or multiple choices.
    /// </summary>
    public QuestionType QuestionType { get; set; } = QuestionType.SingleSelect;

    /// <summary>
    /// Minimum number of options the user must select. Default 1.
    /// </summary>
    public int MinSelections { get; set; } = 1;

    /// <summary>
    /// Maximum number of options the user may select.
    /// For SingleSelect this is typically 1; for MultiSelect set per question.
    /// </summary>
    public int MaxSelections { get; set; } = 1;

    /// <summary>
    /// Whether this question must be answered before proceeding (cannot be skipped).
    /// </summary>
    public bool IsRequired { get; set; } = true;

    /// <summary>
    /// Display order within the onboarding flow. Lower values appear first.
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// Optional: Key of a preceding question this question depends on for conditional branching.
    /// Null = always shown (no branching condition).
    /// </summary>
    [MaxLength(100)]
    public string? DependsOnQuestionKey { get; set; }

    /// <summary>
    /// Optional: The answer Value from the preceding question that must have been selected
    /// for this question to appear. Only evaluated when DependsOnQuestionKey is set.
    /// </summary>
    [MaxLength(200)]
    public string? DependsOnAnswerValue { get; set; }

    /// <summary>
    /// Question text displayed to the user in English.
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string LabelEn { get; set; } = string.Empty;

    /// <summary>
    /// Question text displayed to the user in Arabic.
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string LabelAr { get; set; } = string.Empty;

    /// <summary>
    /// Optional helper/hint text shown beneath the question in English.
    /// </summary>
    [MaxLength(1000)]
    public string? HintEn { get; set; }

    /// <summary>
    /// Optional helper/hint text shown beneath the question in Arabic.
    /// </summary>
    [MaxLength(1000)]
    public string? HintAr { get; set; }

    /// <summary>
    /// Lucide icon name to display alongside the question (e.g. "users", "target").
    /// See: https://lucide.dev/icons/
    /// </summary>
    [MaxLength(100)]
    public string? IconKey { get; set; }

    /// <summary>
    /// If true, this question is system-seeded and cannot be deleted by users.
    /// </summary>
    public bool IsSystem { get; set; }

    // ── Navigation ──

    /// <summary>
    /// Navigation property to the edition category this question is scoped to.
    /// Null when the question is global.
    /// </summary>
    public virtual EditionCategory? EditionCategory { get; set; }

    /// <summary>
    /// The answer options available for this question.
    /// </summary>
    public virtual ICollection<OnboardingAnswerOption> Options { get; set; } =
        new List<OnboardingAnswerOption>();
}

/// <summary>
/// Defines how a user answers an OnboardingQuestion.
/// </summary>
public enum QuestionType
{
    /// <summary>User selects exactly one option.</summary>
    SingleSelect = 0,

    /// <summary>User selects one or more options (within MinSelections / MaxSelections bounds).</summary>
    MultiSelect = 1,
}

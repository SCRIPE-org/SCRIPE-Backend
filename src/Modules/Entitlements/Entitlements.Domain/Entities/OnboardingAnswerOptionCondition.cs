using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Option-level visibility condition for an <see cref="OnboardingAnswerOption"/>.
/// Lets an individual answer option be shown or hidden based on the answer the user
/// gave to an earlier question (e.g. a Q3 priority option that only appears when the
/// Q2 scale answer is one of a set of values).
///
/// Condition <b>evaluation</b> happens client-side; the backend only stores conditions
/// and returns them in the onboarding-flow payload.
/// </summary>
public class OnboardingAnswerOptionCondition : AuditableEntity<Guid>
{
    /// <summary>
    /// FK to the owning <see cref="OnboardingAnswerOption"/>.
    /// </summary>
    public Guid AnswerOptionId { get; set; }

    /// <summary>
    /// Stable Key of the preceding question whose answer this condition reacts to,
    /// e.g. "scale_healthcare".
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string DependsOnQuestionKey { get; set; } = string.Empty;

    /// <summary>
    /// Backing storage for <see cref="MatchValues"/>. The set of answer values that satisfy
    /// this condition is persisted as a single comma-delimited string column for portability
    /// across SQL Server, Oracle, and PostgreSQL (avoids a join table and provider-specific JSON).
    /// Mapped via an EF value converter; not intended to be set directly by callers.
    /// </summary>
    [MaxLength(1000)]
    public string MatchValuesRaw { get; set; } = string.Empty;

    /// <summary>
    /// The set of answer values (for <see cref="DependsOnQuestionKey"/>) that satisfy this
    /// condition. The option is visible (per <see cref="MatchMode"/>) when the user's selected
    /// values for that question intersect this set. Backed by <see cref="MatchValuesRaw"/>.
    /// </summary>
    public IReadOnlyList<string> MatchValues
    {
        get =>
            string.IsNullOrEmpty(MatchValuesRaw)
                ? Array.Empty<string>()
                : MatchValuesRaw.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                );
        set => MatchValuesRaw = value is null ? string.Empty : string.Join(',', value);
    }

    /// <summary>
    /// How <see cref="MatchValues"/> is matched against the user's selected values.
    /// </summary>
    public ConditionMatchMode MatchMode { get; set; } = ConditionMatchMode.AnyOf;

    // ── Navigation ──

    /// <summary>
    /// Navigation property back to the owning answer option.
    /// </summary>
    public virtual OnboardingAnswerOption AnswerOption { get; set; } = null!;
}

/// <summary>
/// Defines how an <see cref="OnboardingAnswerOptionCondition"/>'s match values are compared
/// against the user's selected answer values.
/// </summary>
public enum ConditionMatchMode
{
    /// <summary>
    /// The option is visible if the user's selected values intersect the condition's
    /// <see cref="OnboardingAnswerOptionCondition.MatchValues"/> (any-of / OR semantics).
    /// </summary>
    AnyOf = 0,
}

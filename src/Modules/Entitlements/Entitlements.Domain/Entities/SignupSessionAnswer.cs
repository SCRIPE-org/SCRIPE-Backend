using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Persists a single answer submitted by a user during the signup onboarding flow.
/// Intentionally cross-module-safe: references the SignupSession by its Ref string
/// rather than a foreign key to avoid coupling across module boundaries.
/// Used for session resume and recommendation engine analytics.
/// </summary>
public class SignupSessionAnswer : AuditableEntity<Guid>
{
    /// <summary>
    /// Ties this answer to the in-flight SignupSession by its stable Ref string.
    /// Avoids a cross-module FK while still allowing grouping and resume queries.
    /// </summary>
    [Required]
    [MaxLength(256)]
    public string SignupSessionRef { get; set; } = string.Empty;

    /// <summary>
    /// The question this answer belongs to (e.g. "team_size", "primary_use_case").
    /// Matches OnboardingQuestion.QuestionKey.
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string QuestionKey { get; set; } = string.Empty;

    /// <summary>
    /// The submitted answer serialized as JSON.
    /// Single-select: "\"solo\""
    /// Multi-select:  "[\"compliance\",\"scale\"]"
    /// </summary>
    [Required]
    [MaxLength(4000)]
    public string ValueJson { get; set; } = string.Empty;

    /// <summary>
    /// UTC timestamp of when the user submitted this answer.
    /// </summary>
    public DateTime AnsweredAt { get; set; }
}

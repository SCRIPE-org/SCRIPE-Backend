namespace Entitlements.Application.Abstractions;

/// <summary>
/// Evaluates whether a user's onboarding answers satisfy a recommendation rule's condition JSON.
/// Conditions are declarative equality/membership checks — no code execution.
/// </summary>
public interface IConditionMatcher
{
    /// <summary>
    /// Returns true if all conditions in conditionJson are satisfied by the answers.
    /// Empty condition JSON always returns true (catchall rule).
    /// </summary>
    bool Matches(string conditionJson, IReadOnlyDictionary<string, IReadOnlyList<string>> answers);
}

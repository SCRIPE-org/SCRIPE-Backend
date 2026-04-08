namespace Core.Application.Abstractions.Workflows;

/// <summary>
/// Evaluates JSON-defined conditions against entity property values.
/// Used by workflow conditional branch steps to determine the execution path.
/// </summary>
public interface IConditionEvaluator
{
    /// <summary>
    /// Evaluate a condition expression against context data.
    /// </summary>
    /// <param name="conditionJson">JSON condition definition (property, operator, value, logic).</param>
    /// <param name="contextJson">JSON context data containing entity properties.</param>
    /// <returns>True if the condition is met, false otherwise.</returns>
    bool Evaluate(string conditionJson, string contextJson);

    /// <summary>
    /// Validate that a condition definition is syntactically correct.
    /// </summary>
    /// <param name="conditionJson">JSON condition to validate.</param>
    /// <returns>Validation result with any errors.</returns>
    ConditionValidationResult Validate(string conditionJson);
}

/// <summary>
/// Result of condition validation.
/// </summary>
public record ConditionValidationResult(bool IsValid, IReadOnlyList<string> Errors);

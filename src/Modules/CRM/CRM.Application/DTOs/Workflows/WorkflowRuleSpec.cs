namespace CRM.Application.DTOs.Workflows;

/// <summary>
/// 4-Category workflow rule specification (`Restrict` | `RequestInput` | `ValidateDetails` | `PerformAction`).
/// </summary>
public sealed record WorkflowRuleSpec(
    string Category,
    string RuleTypeKey,
    IReadOnlyDictionary<string, string>? Parameters = null
);

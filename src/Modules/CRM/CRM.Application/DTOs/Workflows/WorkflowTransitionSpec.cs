namespace CRM.Application.DTOs.Workflows;

/// <summary>
/// Domain-agnostic workflow transition specification supporting multi-source <see cref="FromStageKeys"/>.
/// </summary>
public sealed record WorkflowTransitionSpec(
    string Id,
    string NameEn,
    string? NameAr,
    IReadOnlyList<string> FromStageKeys,
    string ToStageKey,
    string DomainEventKey = "GenericEvent",
    bool AllowRollback = true,
    IReadOnlyList<WorkflowRuleSpec>? Rules = null,
    IReadOnlyList<string>? Triggers = null,
    IReadOnlyDictionary<string, string>? Properties = null,
    string? SourcePort = null,
    string? TargetPort = null,
    string Direction = "forward"
);

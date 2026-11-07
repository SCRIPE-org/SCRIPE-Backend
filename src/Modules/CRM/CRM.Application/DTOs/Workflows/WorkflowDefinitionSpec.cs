namespace CRM.Application.DTOs.Workflows;

/// <summary>
/// Domain-agnostic workflow definition specification.
/// </summary>
public sealed record WorkflowDefinitionSpec(
    string Id,
    string Code,
    string EntityType,
    string NameEn,
    string? NameAr,
    int Version,
    IReadOnlyList<WorkflowStageSpec> Stages,
    IReadOnlyList<WorkflowTransitionSpec> Transitions,
    IReadOnlyDictionary<string, string>? Properties = null
);

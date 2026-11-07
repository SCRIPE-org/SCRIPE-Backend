namespace CRM.Application.DTOs.Workflows;

/// <summary>
/// Domain-agnostic workflow stage / status specification (2..N stages).
/// </summary>
public sealed record WorkflowStageSpec(
    string StageKey,
    int SortOrder,
    string StatusCategory,
    string LabelEn,
    string? LabelAr = null,
    int ProbabilityPercent = 50,
    int SlaTargetDays = 0,
    bool TriggersDealConversion = false,
    IReadOnlyList<string>? RequiredExitFields = null,
    IReadOnlyDictionary<string, string>? Properties = null
);

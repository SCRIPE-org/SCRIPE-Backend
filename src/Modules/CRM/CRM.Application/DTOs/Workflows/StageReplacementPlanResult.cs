namespace CRM.Application.DTOs.Workflows;

/// <summary>
/// Result of planning a Safe Delete &amp; Replace status migration (`SCRIPE-750`).
/// </summary>
public sealed record StageReplacementPlanResult(
    bool IsValid,
    string? ErrorCode,
    string? ErrorMessage,
    string RemovedStageKey,
    string ReplacementStageKey,
    int MigratedRecordCount,
    IReadOnlyList<WorkflowStageSpec> RemainingStages
);

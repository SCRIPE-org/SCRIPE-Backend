namespace CRM.Application.DTOs.Workflows;

/// <summary>
/// Deterministic result of evaluating a workflow transition and its 4-category rules.
/// </summary>
public sealed record WorkflowEvaluationResult(
    bool IsAllowed,
    string? ErrorCode,
    string? ErrorMessage,
    WorkflowTransitionSpec? MatchedTransition,
    WorkflowStageSpec? TargetStage,
    bool IsBackward,
    bool TriggersDealConversion,
    bool RequiresReason,
    bool RequiresAuditNote,
    IReadOnlyList<string> RequiredPromptFields,
    IReadOnlyList<string> PostActionsToExecute,
    string DomainEventToEmit
);

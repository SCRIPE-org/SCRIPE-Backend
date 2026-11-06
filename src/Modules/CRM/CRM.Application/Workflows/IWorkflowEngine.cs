namespace CRM.Application.Workflows;

/// <summary>
/// Domain-agnostic Universal Workflow Engine contract (`SCRIPE-751` / `SCRIPE-767`).
/// Designed for zero-dependency extraction into a platform-wide `Scripe.Module.Workflow`
/// serving CRM (Deals & Leads), Venue (Booking Approvals), Academy (Enrollment), and Finance.
/// </summary>
public interface IWorkflowEngine
{
    /// <summary>
    /// Evaluates whether a record can transition from <see cref="WorkflowEvaluationContext.CurrentStageKey"/>
    /// to <see cref="WorkflowEvaluationContext.TargetStageKey"/> against all 4 rule categories.
    /// </summary>
    WorkflowEvaluationResult EvaluateTransition(
        WorkflowDefinitionSpec workflow,
        WorkflowEvaluationContext context);

    /// <summary>
    /// Validates and plans a safe status replacement / record migration before retiring a stage (`SCRIPE-750`).
    /// </summary>
    StageReplacementPlanResult PlanStageReplacement(
        WorkflowDefinitionSpec workflow,
        string stageKeyToRemove,
        string replacementStageKey,
        int activeRecordCount = 0);
}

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
    IReadOnlyDictionary<string, string>? Properties = null
);

/// <summary>
/// 4-Category workflow rule specification (`Restrict` | `RequestInput` | `ValidateDetails` | `PerformAction`).
/// </summary>
public sealed record WorkflowRuleSpec(
    string Category,
    string RuleTypeKey,
    IReadOnlyDictionary<string, string>? Parameters = null
);

/// <summary>
/// Runtime context passed to <see cref="IWorkflowEngine.EvaluateTransition"/>.
/// </summary>
public sealed record WorkflowEvaluationContext(
    string CurrentStageKey,
    string TargetStageKey,
    Guid? ActorUserId = null,
    Guid? LastTransitionActorUserId = null,
    bool IsSystemOrApiTrigger = false,
    bool HasManagerApproval = false,
    bool AllActivitiesCompleted = true,
    bool HasVerifiedParty = false,
    bool HasActiveQuote = false,
    decimal? EstimatedAmount = null,
    DateTime? TargetCloseDate = null,
    string? Reason = null,
    string? AuditNote = null,
    bool ValidateInputProvided = true,
    IReadOnlyCollection<string>? UserPermissions = null,
    IReadOnlyCollection<string>? UserRoles = null,
    IReadOnlyCollection<string>? VisitedStageKeys = null,
    IReadOnlyCollection<string>? BuyingCommitteeRoles = null,
    IReadOnlyDictionary<string, string?>? RecordFields = null,
    Guid? RecordOwnerUserId = null,
    Guid? RecordCreatorUserId = null,
    Guid? OwnerManagerUserId = null,
    Guid? TeamLeadUserId = null,
    IReadOnlyCollection<string>? ApprovedByRoles = null
);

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

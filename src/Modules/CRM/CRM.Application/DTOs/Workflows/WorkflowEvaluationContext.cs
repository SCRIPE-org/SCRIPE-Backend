using CRM.Application.Abstractions;

namespace CRM.Application.DTOs.Workflows;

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
    bool HasVerifiedContact = false,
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
    IReadOnlyCollection<string>? ApprovedByRoles = null,
    string? TransitionId = null,
    bool IsPipelineManager = false
);

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Wire DTO for a persisted CRM commercial approval decision.
/// </summary>
public sealed record CrmApprovalDecisionDto(
    string Id,
    string OpportunityId,
    string? PipelineId,
    string? TransitionId,
    string FromStageKey,
    string ToStageKey,
    string RoleKey,
    string ApproverUserId,
    string Status,
    decimal AmountSnapshot,
    string CurrencyCode,
    string? DecisionNotes,
    string? PayloadHash,
    DateTime DecidedAtUtc
);

/// <summary>
/// Request payload to record an explicit approval or rejection decision on an opportunity transition.
/// </summary>
public sealed record RecordOpportunityApprovalRequestDto(
    string ToStageKey,
    string RoleKey,
    string Status = "Approved",
    string? TransitionId = null,
    string? DecisionNotes = null
);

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

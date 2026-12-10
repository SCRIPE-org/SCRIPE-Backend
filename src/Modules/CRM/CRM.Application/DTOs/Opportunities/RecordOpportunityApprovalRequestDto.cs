namespace CRM.Application.DTOs.Opportunities;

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

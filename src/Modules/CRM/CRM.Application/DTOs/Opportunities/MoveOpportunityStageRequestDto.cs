using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Request payload for moving an Opportunity to an active stage.
/// </summary>
public sealed record MoveOpportunityStageRequestDto(
    string TargetStageKey,
    string? Reason = null,
    string ExpectedRowVersion = "",
    string? CanonicalContactId = null,
    string? AccountId = null,
    decimal? EstimatedAmount = null,
    DateTime? TargetCloseDate = null,
    string? PrimaryContactRole = null,
    bool? SolutionFitConfirmed = null,
    string? StageTransitionNote = null,
    IReadOnlyDictionary<string, string>? CustomFields = null,
    string? CloseNotes = null,
    string? LossReasonCode = null,
    string? CompetitorName = null,
    decimal? ActualAmount = null,
    string? WinReasonCode = null,
    string? TransitionId = null,
    string? ContactId = null,
    string? OwnerUserId = null,
    decimal? DiscountPercent = null,
    string? NextStepSummary = null
);

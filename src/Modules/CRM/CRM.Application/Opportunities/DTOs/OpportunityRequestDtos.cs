using CRM.Domain.Enums;

namespace CRM.Application.Opportunities.DTOs;

/// <summary>
/// Request payload for direct creation of an Opportunity (D2=B).
/// </summary>
public sealed record CreateOpportunityRequestDto(
    string Title,
    decimal EstimatedAmount,
    string CurrencyCode = "SAR",
    string? TargetStageKey = null,
    DateTime? TargetCloseDate = null,
    DealKind DealKind = DealKind.NewBusiness,
    string? PartyId = null,
    string? AccountId = null,
    string? LeadId = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? DirectCreateSource = null,
    string? DirectCreateRationale = null
);

/// <summary>
/// Request payload for moving an Opportunity to an active stage.
/// </summary>
public sealed record MoveOpportunityStageRequestDto(
    string TargetStageKey,
    string? Reason = null,
    string ExpectedRowVersion = ""
);

/// <summary>
/// Request payload for closing an Opportunity as Won or Lost.
/// </summary>
public sealed record CloseOpportunityRequestDto(
    OpportunityStatus Outcome,
    DealKind DealKind = DealKind.NewBusiness,
    HqOutcomeKind? HqOutcomeKind = null,
    string? TargetExistingTenantId = null,
    string? LossReasonCode = null,
    string? CompetitorName = null,
    string? CloseNotes = null,
    string? ApprovalEvidenceRef = null,
    string ExpectedRowVersion = ""
);

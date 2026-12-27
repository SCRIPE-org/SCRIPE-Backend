using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Request payload for direct creation of an Opportunity (D2=B).
/// </summary>
public sealed record CreateOpportunityRequestDto(
    string Title,
    decimal EstimatedAmount,
    string? CurrencyCode = null,
    string? TargetStageKey = null,
    DateTime? TargetCloseDate = null,
    DealKind DealKind = DealKind.NewBusiness,
    string? CanonicalContactId = null,
    string? AccountId = null,
    string? LeadId = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? DirectCreateSource = null,
    string? DirectCreateRationale = null,
    string? PipelineId = null
);

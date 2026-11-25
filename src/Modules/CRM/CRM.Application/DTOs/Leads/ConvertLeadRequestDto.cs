using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Leads;

/// <summary>
/// Request payload for converting a qualified CRM Lead into an Opportunity.
/// </summary>
public sealed record ConvertLeadRequestDto(
    string OpportunityTitle,
    decimal EstimatedAmount,
    string? CurrencyCode = null,
    string? TargetStageKey = null,
    DateTime? TargetCloseDate = null,
    DealKind DealKind = DealKind.NewBusiness,
    string? DirectCreateRationale = null,
    string ExpectedRowVersion = ""
);

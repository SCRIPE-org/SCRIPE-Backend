using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Request payload for updating an existing Opportunity.
/// </summary>
public sealed record UpdateOpportunityRequestDto(
    string Title,
    decimal EstimatedAmount,
    string CurrencyCode = "SAR",
    DateTime? TargetCloseDate = null,
    DealKind DealKind = DealKind.NewBusiness,
    string? AccountId = null,
    string? PartyId = null,
    string ExpectedRowVersion = ""
);

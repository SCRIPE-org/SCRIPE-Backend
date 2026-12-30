using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Request payload for updating an existing Opportunity.
/// </summary>
public sealed record UpdateOpportunityRequestDto(
    string? Title = null,
    decimal? EstimatedAmount = null,
    string? CurrencyCode = null,
    DateTime? TargetCloseDate = null,
    DealKind? DealKind = null,
    string? AccountId = null,
    string? CanonicalContactId = null,
    string ExpectedRowVersion = ""
);

using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Request payload for reopening a closed Opportunity.
/// </summary>
public sealed record ReopenOpportunityRequestDto(
    string Reason,
    string ExpectedRowVersion = ""
);

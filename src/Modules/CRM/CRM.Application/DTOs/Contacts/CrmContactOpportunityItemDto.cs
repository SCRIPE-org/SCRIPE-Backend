namespace CRM.Application.DTOs.Contacts;

/// <summary>
/// Summary DTO for an opportunity linked to a commercial contact.
/// </summary>
public sealed record CrmContactOpportunityItemDto(
    string Id,
    string Title,
    string StageKey,
    string StageLabelEn,
    string? StageLabelAr,
    string Status,
    decimal? EstimatedAmount,
    string CurrencyCode,
    DateTime? TargetCloseDate
);

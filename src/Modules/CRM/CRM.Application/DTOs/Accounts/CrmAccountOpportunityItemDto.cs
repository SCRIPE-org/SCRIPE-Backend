using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Accounts;

/// <summary>
/// Linked opportunity summary item within an Account 360 response.
/// </summary>
public sealed record CrmAccountOpportunityItemDto(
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

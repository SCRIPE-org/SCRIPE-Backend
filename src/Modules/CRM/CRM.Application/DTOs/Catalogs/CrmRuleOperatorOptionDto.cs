namespace CRM.Application.DTOs.Catalogs;

/// <summary>
/// Represents CrmRuleOperatorOptionDto in the CRM module.
/// </summary>
public sealed record CrmRuleOperatorOptionDto(
    string Key,
    string Symbol,
    string LabelEn,
    string LabelAr
);

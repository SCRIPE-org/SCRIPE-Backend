namespace CRM.Application.DTOs.Catalogs;
/// <summary>
/// Represents CrmRuleCatalogTemplateDto in the CRM module.
/// </summary>

public sealed record CrmRuleCatalogTemplateDto(
    string RuleTypeKey,
    string Category,
    string TitleEn,
    string TitleAr,
    string DescriptionEn,
    string DescriptionAr,
    IReadOnlyDictionary<string, string>? DefaultConfig = null
);

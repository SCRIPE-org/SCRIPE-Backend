namespace CRM.Application.DTOs.Catalogs;

/// <summary>
/// Represents CrmRecordPrincipalDto in the CRM module.
/// </summary>
public sealed record CrmRecordPrincipalDto(
    string Key,
    string NameEn,
    string NameAr,
    string DescriptionEn,
    string DescriptionAr
);

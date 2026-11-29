namespace CRM.Application.DTOs.Catalogs;

/// <summary>
/// Represents CrmBuyingCommitteeRoleOptionDto in the CRM module.
/// </summary>
public sealed record CrmBuyingCommitteeRoleOptionDto(
    string Key,
    string LabelEn,
    string LabelAr,
    bool IsSystem = true
);

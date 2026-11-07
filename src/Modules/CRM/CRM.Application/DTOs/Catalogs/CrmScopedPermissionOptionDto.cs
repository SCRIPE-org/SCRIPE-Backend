namespace CRM.Application.DTOs.Catalogs;
/// <summary>
/// Represents CrmScopedPermissionOptionDto in the CRM module.
/// </summary>

public sealed record CrmScopedPermissionOptionDto(
    string Key,
    string LabelEn,
    string LabelAr,
    string Category
);

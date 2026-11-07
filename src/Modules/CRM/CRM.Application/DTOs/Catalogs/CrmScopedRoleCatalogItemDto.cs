namespace CRM.Application.DTOs.Catalogs;
/// <summary>
/// Represents CrmScopedRoleCatalogItemDto in the CRM module.
/// </summary>

public sealed record CrmScopedRoleCatalogItemDto(
    string Id,
    string Key,
    string NameEn,
    string NameAr,
    string DescriptionEn,
    string DescriptionAr,
    IReadOnlyList<string> Permissions,
    decimal? MaxApprovalThresholdAmount,
    string? BackupRoleKey,
    string Color,
    bool IsSystem = true
);

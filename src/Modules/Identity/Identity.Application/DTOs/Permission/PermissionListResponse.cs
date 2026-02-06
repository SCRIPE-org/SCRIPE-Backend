namespace Identity.Application.DTOs.Permission;

/// <summary>
/// Response DTO for permission list (GET list)
/// </summary>
public sealed record PermissionListResponse(
    string Id,
    string PermissionCode,
    string? DescriptionEn,
    string? DescriptionAr,
    string? Category
);

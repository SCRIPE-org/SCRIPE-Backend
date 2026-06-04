namespace Identity.Application.DTOs.Permission;

/// <summary>
/// Response DTO for permissions grouped by module → category.
/// The full hierarchy: Module → Categories[] → Permissions[].
/// </summary>
public sealed record PermissionModuleGroup(
    string Module,
    IReadOnlyList<PermissionCategoryGroup> Categories
);

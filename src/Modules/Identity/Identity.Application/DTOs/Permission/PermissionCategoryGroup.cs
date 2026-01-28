namespace Identity.Application.DTOs.Permission;

/// <summary>
/// Response DTO for grouped permissions by category
/// </summary>
public sealed record PermissionCategoryGroup(
    string Category,
    IReadOnlyList<PermissionResponse> Permissions
);

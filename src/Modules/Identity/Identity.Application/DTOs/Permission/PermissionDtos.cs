using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Permission;

/// <summary>
/// DTO for creating a permission (POST) - Usually admin only
/// </summary>
public sealed record CreatePermissionRequest(
    [Required][MaxLength(100)] string Resource,
    [Required][MaxLength(50)] string Action,
    [MaxLength(50)] string DefaultScope = "own_site",
    [MaxLength(500)] string? Description = null,
    [MaxLength(100)] string? Category = null,
    int DisplayOrder = 0
);

/// <summary>
/// DTO for updating a permission (PUT)
/// </summary>
public sealed record UpdatePermissionRequest(
    [MaxLength(500)] string? Description,
    [MaxLength(100)] string? Category,
    [MaxLength(50)] string DefaultScope,
    int DisplayOrder
);

/// <summary>
/// DTO for permission response (GET)
/// </summary>
public sealed record PermissionResponse(
    string Id,
    string Resource,
    string Action,
    string PermissionCode,
    string DefaultScope,
    string? Description,
    string? Category,
    int DisplayOrder,
    bool IsSystem,
    bool IsActive
);

/// <summary>
/// DTO for permission list response
/// </summary>
public sealed record PermissionListResponse(
    string Id,
    string PermissionCode,
    string? Description,
    string? Category
);

/// <summary>
/// DTO for grouped permissions by category
/// </summary>
public sealed record PermissionCategoryGroup(
    string Category,
    IReadOnlyList<PermissionResponse> Permissions
);

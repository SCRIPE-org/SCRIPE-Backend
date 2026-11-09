using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Request DTO for creating a menu item.
/// </summary>
public sealed record CreateMenuItemRequest(
    [Required] [MaxLength(100)] string Slug,
    [Required] [MaxLength(200)] string NameEn,
    [Required] [MaxLength(200)] string NameAr,
    [MaxLength(500)] string? Href,
    [MaxLength(100)] string? Icon,
    int Order,
    string? ParentMenuItemId,
    [MaxLength(100)] string? Resource,
    [MaxLength(2000)] string? TenantScopeJson,
    [MaxLength(100)] string? FeatureFlag,
    string? WorkspaceId = null,
    bool RequiresTenantContext = false
);

/// <summary>
/// Request DTO for updating a menu item.
/// </summary>
public sealed record UpdateMenuItemRequest(
    [Required] [MaxLength(100)] string Slug,
    [Required] [MaxLength(200)] string NameEn,
    [Required] [MaxLength(200)] string NameAr,
    [MaxLength(500)] string? Href,
    [MaxLength(100)] string? Icon,
    int Order,
    string? ParentMenuItemId,
    [MaxLength(100)] string? Resource,
    [MaxLength(2000)] string? TenantScopeJson,
    [MaxLength(100)] string? FeatureFlag,
    bool IsActive,
    string? WorkspaceId = null,
    bool RequiresTenantContext = false
)
{
    public byte[]? RowVersion { get; set; }
}

/// <summary>
/// Request DTO for reordering menu items (drag-drop).
/// </summary>
public sealed record ReorderMenuItemsRequest(IReadOnlyList<ReorderItemDto> Items);

/// <summary>
/// Single menu item's new position in drag-drop reorder.
/// </summary>
public sealed record ReorderItemDto(string Id, int Order, string? ParentMenuItemId);

/// <summary>
/// Request DTO for setting role-menu visibility.
/// </summary>
public sealed record SetRoleMenuVisibilityRequest(string RoleId, string MenuItemId, bool IsVisible);

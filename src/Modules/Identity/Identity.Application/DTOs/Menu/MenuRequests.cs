using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Request DTO for creating a menu item.
/// </summary>
public sealed record CreateMenuItemRequest(
    [Required][MaxLength(100)] string Slug,
    [Required][MaxLength(200)] string Name,
    [MaxLength(500)] string? Href,
    [MaxLength(100)] string? Icon,
    int Order,
    Guid? ParentMenuItemId,
    [MaxLength(100)] string? Resource,
    [MaxLength(2000)] string? TenantScopeJson,
    [MaxLength(100)] string? FeatureFlag
);

/// <summary>
/// Request DTO for updating a menu item.
/// </summary>
public sealed record UpdateMenuItemRequest(
    [Required][MaxLength(100)] string Slug,
    [Required][MaxLength(200)] string Name,
    [MaxLength(500)] string? Href,
    [MaxLength(100)] string? Icon,
    int Order,
    Guid? ParentMenuItemId,
    [MaxLength(100)] string? Resource,
    [MaxLength(2000)] string? TenantScopeJson,
    [MaxLength(100)] string? FeatureFlag,
    bool IsActive
);

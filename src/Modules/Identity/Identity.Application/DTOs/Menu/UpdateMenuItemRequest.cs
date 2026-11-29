using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Menu;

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
    /// <summary>Gets or sets the optimistic concurrency token for the menu item.</summary>
    public byte[]? RowVersion { get; set; }
}

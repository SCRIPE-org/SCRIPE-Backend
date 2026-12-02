using System.ComponentModel.DataAnnotations;

namespace Entitlements.Application.DTOs;

/// <summary>
/// Response DTO containing detailed information about an edition category.
/// </summary>
public sealed record EditionCategoryResponse(
    string Id,
    string Name,
    string DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    int SortOrder,
    bool IsSystem,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

/// <summary>
/// Response DTO for listing edition categories (lightweight).
/// </summary>
public sealed record EditionCategoryListResponse(
    string Id,
    string Name,
    string DisplayNameEn,
    string? DisplayNameAr,
    int SortOrder,
    bool IsSystem,
    DateTime CreatedAt
);

/// <summary>
/// Request DTO for creating an edition category.
/// </summary>
public sealed record CreateEditionCategoryRequest(
    [Required] [MaxLength(100)] string Name,
    [Required] [MaxLength(200)] string DisplayNameEn,
    [MaxLength(200)] string? DisplayNameAr = null,
    [MaxLength(500)] string? Description = null,
    int SortOrder = 0
);

/// <summary>
/// Request DTO for updating an edition category.
/// </summary>
public sealed record UpdateEditionCategoryRequest(
    [Required] [MaxLength(100)] string Name,
    [Required] [MaxLength(200)] string DisplayNameEn,
    [MaxLength(200)] string? DisplayNameAr = null,
    [MaxLength(500)] string? Description = null,
    int SortOrder = 0
)
{
    public byte[]? RowVersion { get; set; }
}

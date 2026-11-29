using System.ComponentModel.DataAnnotations;

namespace Entitlements.Application.DTOs;

/// <summary>
/// Request DTO for updating a feature
/// </summary>
public sealed record UpdateFeatureRequest(
    [Required] [MaxLength(200)] string Name,
    [Required] string ValueType,
    [Required] [MaxLength(500)] string DefaultValue,
    [Required] [MaxLength(100)] string Module,
    [MaxLength(500)] string? Description,
    [MaxLength(300)] string? DisplayNameEn = null,
    [MaxLength(300)] string? DisplayNameAr = null,
    [MaxLength(100)] string? Category = null,
    int SortOrder = 0,
    bool IsMarketingOnly = false,
    bool IsVisibleInUI = true
)
{
    public byte[]? RowVersion { get; set; }
}

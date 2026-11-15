using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Request DTO for updating a user group.
/// </summary>
public sealed record UpdateUserGroupRequest(
    [Required] [MaxLength(100)] string NameEn,
    [Required] [MaxLength(100)] string NameAr,
    [MaxLength(500)] string? DescriptionEn,
    [MaxLength(500)] string? DescriptionAr,
    [Required] [MinLength(1)] IReadOnlyList<string> RoleIds,
    bool IsActive
)
{
    /// <summary>Gets or sets the optimistic concurrency token for the user group.</summary>
    public byte[]? RowVersion { get; set; }
}

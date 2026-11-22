using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Role;

/// <summary>
/// Request DTO for updating a role
/// </summary>
public sealed record UpdateRoleRequest(
    [Required] [MaxLength(100)] string NameEn,
    [Required] [MaxLength(100)] string NameAr,
    [MaxLength(500)] string? DescriptionEn,
    [MaxLength(500)] string? DescriptionAr,
    int Priority,
    [MaxLength(128)] string? DefaultLandingTarget = null,
    bool IsLandingEnforced = false
)
{
    /// <summary>Gets or sets the optimistic concurrency token for concurrent update protection.</summary>
    public byte[]? RowVersion { get; set; }
}

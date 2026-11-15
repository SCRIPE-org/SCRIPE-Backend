using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request DTO for updating a tenant
/// </summary>
public sealed record UpdateTenantRequest(
    [Required] [MaxLength(200)] string Name,
    [MaxLength(500)] string? Description,
    [MaxLength(500)] string? Address,
    bool? IsActive,
    [MaxLength(2)] string? CountryCode = null,
    [MaxLength(50)] string? TimeZone = null
)
{
    /// <summary>Gets or sets the optimistic concurrency token for concurrent update protection.</summary>
    public byte[]? RowVersion { get; set; }
}

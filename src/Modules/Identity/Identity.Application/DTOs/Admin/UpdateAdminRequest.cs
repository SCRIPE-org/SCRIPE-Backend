using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for updating an admin (full update)
/// </summary>
public sealed record UpdateAdminRequest(
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [Phone] [MaxLength(20)] string? PhoneNumber,
    [EmailAddress] [MaxLength(200)] string? Email,
    string? Notes,
    bool? IsActive
)
{
    /// <summary>Gets or sets the optimistic concurrency token for concurrent update protection.</summary>
    public byte[]? RowVersion { get; set; }
}

using System.ComponentModel.DataAnnotations;

namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Update site request DTO
/// </summary>
public sealed class UpdateSiteRequest
{
    [Required]

    [MaxLength(200)]

    public string Name { get; set; } = null!;

    [Required]

    public string BranchId { get; set; } = null!;


    [MaxLength(500)]

    public string? Address { get; set; }


    [MaxLength(64)]

    public string? TimeZone { get; set; }


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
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

    public Guid BranchId { get; set; }


    [MaxLength(500)]

    public string? Address { get; set; }


    [MaxLength(64)]

    public string? TimeZone { get; set; }

}
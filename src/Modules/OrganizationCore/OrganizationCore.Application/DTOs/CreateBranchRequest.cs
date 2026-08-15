using System.ComponentModel.DataAnnotations;

namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Create branch request DTO
/// </summary>
public sealed class CreateBranchRequest
{
    [Required]

    [MaxLength(200)]

    public string Name { get; set; } = null!;

    [Required]

    public string BusinessUnitId { get; set; } = null!;


    [MaxLength(64)]

    public string? TimeZone { get; set; }

}
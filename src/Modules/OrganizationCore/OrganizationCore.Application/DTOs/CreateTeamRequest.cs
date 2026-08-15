using System.ComponentModel.DataAnnotations;

namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Create team request DTO
/// </summary>
public sealed class CreateTeamRequest
{
    [Required]

    [MaxLength(200)]

    public string Name { get; set; } = null!;

    [Required]

    public string DepartmentId { get; set; } = null!;

}
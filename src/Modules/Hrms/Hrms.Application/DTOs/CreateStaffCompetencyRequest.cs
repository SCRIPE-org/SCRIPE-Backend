using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Create staffCompetency request DTO
/// </summary>
public sealed class CreateStaffCompetencyRequest
{
    [Required]

    public string StaffMemberId { get; set; } = null!;

    [Required]

    [MaxLength(200)]

    public string CompetencyName { get; set; } = null!;

    [Required]

    public string Level { get; set; } = null!;

}
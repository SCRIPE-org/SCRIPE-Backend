using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Update staffCompetency request DTO
/// </summary>
public sealed class UpdateStaffCompetencyRequest
{
    [Required]

    public string StaffMemberId { get; set; } = null!;

    [Required]

    [MaxLength(200)]

    public string CompetencyName { get; set; } = null!;

    [Required]

    public string Level { get; set; } = null!;


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Create employmentRecord request DTO
/// </summary>
public sealed class CreateEmploymentRecordRequest
{
    [Required]

    public string StaffMemberId { get; set; } = null!;

    [Required]

    public string EmploymentType { get; set; } = null!;

    [Required]

    public DateTime StartDate { get; set; }


    public DateTime? EndDate { get; set; }

}
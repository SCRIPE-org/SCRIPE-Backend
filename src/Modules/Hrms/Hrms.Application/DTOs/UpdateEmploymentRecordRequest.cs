using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Update employmentRecord request DTO
/// </summary>
public sealed class UpdateEmploymentRecordRequest
{
    [Required]

    public string StaffMemberId { get; set; } = null!;

    [Required]

    public string EmploymentType { get; set; } = null!;

    [Required]

    public DateTime StartDate { get; set; }


    public DateTime? EndDate { get; set; }


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
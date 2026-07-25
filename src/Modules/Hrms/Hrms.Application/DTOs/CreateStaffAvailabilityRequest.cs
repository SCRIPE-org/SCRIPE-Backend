using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Create staffAvailability request DTO
/// </summary>
public sealed class CreateStaffAvailabilityRequest
{
    [Required]

    public string StaffMemberId { get; set; } = null!;

    [Required]

    public int DayOfWeek { get; set; }

    [Required]

    public string StartTime { get; set; } = null!;

    [Required]

    public string EndTime { get; set; } = null!;


    public bool IsAvailable { get; set; }

}
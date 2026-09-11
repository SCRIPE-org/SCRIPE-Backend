using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Update staffAvailability request DTO
/// </summary>
public sealed class UpdateStaffAvailabilityRequest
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


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Create staffAssignment request DTO
/// </summary>
public sealed class CreateStaffAssignmentRequest
{
    [Required]

    public string StaffMemberId { get; set; } = null!;

    [Required]

    public string OrganizationUnitId { get; set; } = null!;

    [Required]

    public string AssignmentType { get; set; } = null!;

    [Required]

    public DateTime ValidFrom { get; set; }


    public DateTime? ValidTo { get; set; }

}
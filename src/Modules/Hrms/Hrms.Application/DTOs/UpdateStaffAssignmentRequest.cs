using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Update staffAssignment request DTO
/// </summary>
public sealed class UpdateStaffAssignmentRequest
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


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
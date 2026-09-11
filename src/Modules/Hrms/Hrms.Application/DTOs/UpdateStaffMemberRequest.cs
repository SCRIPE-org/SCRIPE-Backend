using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Update staffMember request DTO
/// </summary>
public sealed class UpdateStaffMemberRequest
{

    public string? IdentityUserId { get; set; }

    [Required]

    [MaxLength(200)]

    public string FirstName { get; set; } = null!;

    [Required]

    [MaxLength(200)]

    public string LastName { get; set; } = null!;


    [MaxLength(320)]

    public string? Email { get; set; }


    [MaxLength(200)]

    public string? JobTitle { get; set; }


    public bool IsActive { get; set; }


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
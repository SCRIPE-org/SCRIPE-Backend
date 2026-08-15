using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Create staffMember request DTO
/// </summary>
public sealed class CreateStaffMemberRequest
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

}
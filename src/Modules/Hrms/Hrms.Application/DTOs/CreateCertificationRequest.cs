using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Create certification request DTO
/// </summary>
public sealed class CreateCertificationRequest
{
    [Required]

    public string StaffMemberId { get; set; } = null!;

    [Required]

    [MaxLength(200)]

    public string Name { get; set; } = null!;


    [MaxLength(200)]

    public string? Issuer { get; set; }

    [Required]

    public DateTime IssuedOn { get; set; }


    public DateTime? ExpiresOn { get; set; }

}
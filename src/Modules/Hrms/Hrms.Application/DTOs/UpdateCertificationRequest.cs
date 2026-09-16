using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Update certification request DTO
/// </summary>
public sealed class UpdateCertificationRequest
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


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
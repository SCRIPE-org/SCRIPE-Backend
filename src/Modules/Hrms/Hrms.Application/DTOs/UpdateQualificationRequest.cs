using System.ComponentModel.DataAnnotations;

namespace Hrms.Application.DTOs;

/// <summary>
/// Update qualification request DTO
/// </summary>
public sealed class UpdateQualificationRequest
{
    [Required]

    public string StaffMemberId { get; set; } = null!;

    [Required]

    [MaxLength(200)]

    public string Title { get; set; } = null!;


    [MaxLength(200)]

    public string? Institution { get; set; }


    public DateTime? AwardedOn { get; set; }


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
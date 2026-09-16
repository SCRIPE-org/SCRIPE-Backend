using System.ComponentModel.DataAnnotations;

namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Update legalEntity request DTO
/// </summary>
public sealed class UpdateLegalEntityRequest
{
    [Required]

    [MaxLength(200)]

    public string Name { get; set; } = null!;


    [MaxLength(100)]

    public string? RegistrationNumber { get; set; }

    [Required]

    [MaxLength(2)]

    public string Country { get; set; } = null!;


    [MaxLength(64)]

    public string? DefaultTimeZone { get; set; }


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
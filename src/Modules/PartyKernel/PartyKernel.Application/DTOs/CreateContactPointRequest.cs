using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Create contactPoint request DTO
/// </summary>
public sealed class CreateContactPointRequest
{
    [Required]

    public Guid PartyId { get; set; }

    [Required]

    public ContactPointType Type { get; set; }

    [Required]

    [MaxLength(300)]

    public string Value { get; set; } = null!;


    public bool IsPrimary { get; set; }

}
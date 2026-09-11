using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Update contactPoint request DTO
/// </summary>
public sealed class UpdateContactPointRequest
{
    [Required]

    public Guid PartyId { get; set; }

    [Required]

    public ContactPointType Type { get; set; }

    [Required]

    [MaxLength(300)]

    public string Value { get; set; } = null!;


    public bool IsPrimary { get; set; }


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
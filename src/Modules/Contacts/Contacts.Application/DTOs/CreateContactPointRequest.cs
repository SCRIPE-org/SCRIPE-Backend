using System.ComponentModel.DataAnnotations;

namespace Contacts.Application.DTOs;

/// <summary>
/// Create contactPoint request DTO
/// </summary>
public sealed class CreateContactPointRequest
{
    [Required]
    /// <summary>Opaque encrypted canonical Contact ID returned by the Contact API.</summary>
    public string ContactId { get; set; } = string.Empty;

    [Required]
    public ContactPointType Type { get; set; }

    [Required]
    [MaxLength(300)]
    public string Value { get; set; } = null!;

    public bool IsPrimary { get; set; }
}

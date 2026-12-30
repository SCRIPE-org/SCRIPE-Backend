using System.ComponentModel.DataAnnotations;

namespace Contacts.Application.DTOs;

/// <summary>
/// Update contactRelationship request DTO
/// </summary>
public sealed class UpdateContactRelationshipRequest
{
    [Required]
    [StringLength(200)]
    public string SourceContactId { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string TargetContactId { get; set; } = string.Empty;

    [Required]
    public ContactRelationshipType RelationshipType { get; set; }

    [Required]
    public DateTime ValidFrom { get; set; }

    public DateTime? ValidTo { get; set; }

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}

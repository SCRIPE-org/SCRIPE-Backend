using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Update partyRelationship request DTO
/// </summary>
public sealed class UpdatePartyRelationshipRequest
{
    [Required]

    [StringLength(200)]
    public string SourcePartyId { get; set; } = string.Empty;

    [Required]

    [StringLength(200)]
    public string TargetPartyId { get; set; } = string.Empty;

    [Required]

    public PartyRelationshipType RelationshipType { get; set; }

    [Required]

    public DateTime ValidFrom { get; set; }


    public DateTime? ValidTo { get; set; }


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}

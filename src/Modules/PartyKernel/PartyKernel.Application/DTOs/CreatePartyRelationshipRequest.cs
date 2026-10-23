using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Create partyRelationship request DTO
/// </summary>
public sealed class CreatePartyRelationshipRequest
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

}

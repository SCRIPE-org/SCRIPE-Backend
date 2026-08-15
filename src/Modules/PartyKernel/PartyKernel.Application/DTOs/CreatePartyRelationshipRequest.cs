using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Create partyRelationship request DTO
/// </summary>
public sealed class CreatePartyRelationshipRequest
{
    [Required]

    public Guid SourcePartyId { get; set; }

    [Required]

    public Guid TargetPartyId { get; set; }

    [Required]

    public PartyRelationshipType RelationshipType { get; set; }

    [Required]

    public DateTime ValidFrom { get; set; }


    public DateTime? ValidTo { get; set; }

}
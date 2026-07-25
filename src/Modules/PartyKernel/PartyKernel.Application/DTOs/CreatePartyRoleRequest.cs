using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Create partyRole request DTO
/// </summary>
public sealed class CreatePartyRoleRequest
{
    [Required]

    public Guid PartyId { get; set; }

    [Required]

    public PartyRoleType RoleType { get; set; }

    [Required]

    public DateTime ValidFrom { get; set; }


    public DateTime? ValidTo { get; set; }

}
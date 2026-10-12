using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Create partyRole request DTO
/// </summary>
public sealed class CreatePartyRoleRequest
{
    [Required]

    public string PartyId { get; set; } = string.Empty;

    [Required]

    public PartyRoleType RoleType { get; set; }

    [Required]

    public DateTime ValidFrom { get; set; }


    public DateTime? ValidTo { get; set; }

}
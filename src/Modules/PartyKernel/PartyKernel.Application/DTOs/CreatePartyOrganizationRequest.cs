using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Create partyOrganization request DTO
/// </summary>
public sealed class CreatePartyOrganizationRequest
{
    [Required]

    public Guid PartyId { get; set; }

    [Required]

    [MaxLength(300)]

    public string LegalName { get; set; } = null!;


    [MaxLength(100)]

    public string? TaxId { get; set; }

}
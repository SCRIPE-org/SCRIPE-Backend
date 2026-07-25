using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Update partyOrganization request DTO
/// </summary>
public sealed class UpdatePartyOrganizationRequest
{
    [Required]

    public Guid PartyId { get; set; }

    [Required]

    [MaxLength(300)]

    public string LegalName { get; set; } = null!;


    [MaxLength(100)]

    public string? TaxId { get; set; }

}
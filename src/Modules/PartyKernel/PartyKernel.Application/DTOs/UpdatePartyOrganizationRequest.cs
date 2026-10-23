using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Update partyOrganization request DTO
/// </summary>
public sealed class UpdatePartyOrganizationRequest
{
    [Required]

    public string PartyId { get; set; } = string.Empty;

    [Required]

    [MaxLength(300)]

    public string LegalName { get; set; } = null!;


    [MaxLength(100)]

    public string? TaxId { get; set; }


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Update partyRole request DTO
/// </summary>
public sealed class UpdatePartyRoleRequest
{
    [Required]

    public Guid PartyId { get; set; }

    [Required]

    public PartyRoleType RoleType { get; set; }

    [Required]

    public DateTime ValidFrom { get; set; }


    public DateTime? ValidTo { get; set; }


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
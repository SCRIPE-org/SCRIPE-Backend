using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Update partyPerson request DTO
/// </summary>
public sealed class UpdatePartyPersonRequest
{
    [Required]

    public string PartyId { get; set; } = string.Empty;

    [Required]

    [MaxLength(150)]

    public string FirstName { get; set; } = null!;

    [Required]

    [MaxLength(150)]

    public string LastName { get; set; } = null!;


    public DateTime? DateOfBirth { get; set; }


    public bool IsMinor { get; set; }


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
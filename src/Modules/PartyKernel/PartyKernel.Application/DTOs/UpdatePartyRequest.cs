using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Update party request DTO
/// </summary>
public sealed class UpdatePartyRequest
{
    [Required]

    public PartyType Type { get; set; }

    [Required]

    [MaxLength(300)]

    public string DisplayName { get; set; } = null!;


    public Guid? LinkedAdminId { get; set; }


    public Guid? LinkedUserId { get; set; }


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
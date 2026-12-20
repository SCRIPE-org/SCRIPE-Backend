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

    /// <summary>Opaque encrypted identifier of the linked Admin, when assigned.</summary>
    [MaxLength(128)]
    public string? LinkedAdminId { get; set; }

    /// <summary>Opaque encrypted identifier of the linked User, when assigned.</summary>
    [MaxLength(128)]
    public string? LinkedCustomerAccountId { get; set; }

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}

using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Create party request DTO
/// </summary>
public sealed class CreatePartyRequest
{
    [Required]
    [EnumDataType(typeof(PartyType))]

    public PartyType Type { get; set; }

    [Required]

    [MaxLength(300)]

    public string DisplayName { get; set; } = null!;


    /// <summary>Opaque encrypted identifier of the linked Admin, when assigned.</summary>
    [MaxLength(128)]
    public string? LinkedAdminId { get; set; }


    /// <summary>Opaque encrypted identifier of the linked User, when assigned.</summary>
    [MaxLength(128)]
    public string? LinkedUserId { get; set; }

}

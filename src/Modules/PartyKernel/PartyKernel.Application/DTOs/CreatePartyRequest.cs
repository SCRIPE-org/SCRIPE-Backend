using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Create party request DTO
/// </summary>
public sealed class CreatePartyRequest
{
    [Required]

    public PartyType Type { get; set; }

    [Required]

    [MaxLength(300)]

    public string DisplayName { get; set; } = null!;


    public Guid? LinkedAdminId { get; set; }


    public Guid? LinkedUserId { get; set; }

}
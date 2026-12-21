using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Create party request DTO
/// </summary>
public sealed class CreatePartyRequest
{
    // Nullable so an omitted JSON property cannot silently bind to Person (enum value 0).
    // PartiesController validates that a supported type was explicitly supplied and returns
    // the standard Result validation error for both missing and unsupported values.
    public PartyType? Type { get; set; }

    [Required]
    [MaxLength(300)]
    public string DisplayName { get; set; } = null!;

    /// <summary>Opaque encrypted identifier of the linked Admin, when assigned.</summary>
    [MaxLength(128)]
    public string? LinkedAdminId { get; set; }

    /// <summary>Opaque encrypted identifier of the linked User, when assigned.</summary>
    [MaxLength(128)]
    public string? LinkedCustomerAccountId { get; set; }
}

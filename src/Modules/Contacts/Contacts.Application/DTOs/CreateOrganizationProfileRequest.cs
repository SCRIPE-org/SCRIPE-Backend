using System.ComponentModel.DataAnnotations;

namespace Contacts.Application.DTOs;

/// <summary>
/// Create organizationProfile request DTO
/// </summary>
public sealed class CreateOrganizationProfileRequest
{
    [Required]
    public string ContactId { get; set; } = string.Empty;

    [Required]
    [MaxLength(300)]
    public string LegalName { get; set; } = null!;

    [MaxLength(100)]
    public string? TaxId { get; set; }
}

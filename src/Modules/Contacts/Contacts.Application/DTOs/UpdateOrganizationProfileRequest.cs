using System.ComponentModel.DataAnnotations;

namespace Contacts.Application.DTOs;

/// <summary>
/// Update organizationProfile request DTO
/// </summary>
public sealed class UpdateOrganizationProfileRequest
{
    [Required]
    public string ContactId { get; set; } = string.Empty;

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

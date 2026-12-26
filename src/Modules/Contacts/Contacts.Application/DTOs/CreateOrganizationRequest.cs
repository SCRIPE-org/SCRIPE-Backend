using System.ComponentModel.DataAnnotations;

namespace Contacts.Application.DTOs;

/// <summary>
/// Creates a Contact and its Organization profile atomically.
/// </summary>
public sealed class CreateOrganizationRequest
{
    [Required]
    [MaxLength(300)]
    public string LegalName { get; set; } = null!;

    [MaxLength(300)]
    public string? DisplayName { get; set; }

    [MaxLength(100)]
    public string? TaxId { get; set; }
}

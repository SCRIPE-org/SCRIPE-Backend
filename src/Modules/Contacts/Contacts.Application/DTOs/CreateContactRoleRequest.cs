using System.ComponentModel.DataAnnotations;

namespace Contacts.Application.DTOs;

/// <summary>
/// Create contactRole request DTO
/// </summary>
public sealed class CreateContactRoleRequest
{
    [Required]
    public string ContactId { get; set; } = string.Empty;

    [Required]
    public ContactRoleType RoleType { get; set; }

    [Required]
    public DateTime ValidFrom { get; set; }

    public DateTime? ValidTo { get; set; }
}

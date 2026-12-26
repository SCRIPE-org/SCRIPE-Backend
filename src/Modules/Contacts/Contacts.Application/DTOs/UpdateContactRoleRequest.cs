using System.ComponentModel.DataAnnotations;

namespace Contacts.Application.DTOs;

/// <summary>
/// Update contactRole request DTO
/// </summary>
public sealed class UpdateContactRoleRequest
{
    [Required]
    public string ContactId { get; set; } = string.Empty;

    [Required]
    public ContactRoleType RoleType { get; set; }

    [Required]
    public DateTime ValidFrom { get; set; }

    public DateTime? ValidTo { get; set; }

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}

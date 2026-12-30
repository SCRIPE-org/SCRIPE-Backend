using System.ComponentModel.DataAnnotations;

namespace Contacts.Application.DTOs;

/// <summary>
/// Update contact request DTO
/// </summary>
public sealed class UpdateContactRequest
{
    [Required]
    public ContactType Type { get; set; }

    [Required]
    [MaxLength(300)]
    public string DisplayName { get; set; } = null!;

    /// <summary>Opaque encrypted identifier of the linked User, when assigned.</summary>
    [MaxLength(128)]
    public string? LinkedUserId { get; set; }

    /// <summary>Opaque encrypted identifier of the linked User, when assigned.</summary>
    [MaxLength(128)]
    public string? LinkedCustomerAccountId { get; set; }

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}

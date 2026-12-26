using System.ComponentModel.DataAnnotations;

namespace Contacts.Application.DTOs;

/// <summary>
/// Update personProfile request DTO
/// </summary>
public sealed class UpdatePersonProfileRequest
{
    [Required]
    public string ContactId { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? FirstName { get; set; }

    [MaxLength(150)]
    public string? LastName { get; set; }

    public DateTime? DateOfBirth { get; set; }

    public bool IsMinor { get; set; }

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}

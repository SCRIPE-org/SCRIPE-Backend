using System.ComponentModel.DataAnnotations;

namespace Contacts.Application.DTOs;

/// <summary>
/// Create personProfile request DTO
/// </summary>
public sealed class CreatePersonProfileRequest
{
    [Required]
    public string ContactId { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string FirstName { get; set; } = null!;

    [Required]
    [MaxLength(150)]
    public string LastName { get; set; } = null!;

    public DateTime? DateOfBirth { get; set; }

    public bool IsMinor { get; set; }
}

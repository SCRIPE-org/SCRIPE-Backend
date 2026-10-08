using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>
/// Creates a Party and its Person profile atomically. FullName is preserved as entered;
/// this request does not ask clients to guess a family name.
/// </summary>
public sealed class CreatePersonRequest
{
    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = null!;

    public DateTime? DateOfBirth { get; set; }
    public bool IsMinor { get; set; }
}

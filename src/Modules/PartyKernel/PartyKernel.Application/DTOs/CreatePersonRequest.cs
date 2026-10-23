using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>Canonical Person identity input; structured parts are optional and never inferred.</summary>
public sealed class CreatePersonRequest
{
    [Required, StringLength(300, MinimumLength = 1)]
    public string FullName { get; set; } = null!;

    [StringLength(300)]
    public string? DisplayName { get; set; }

    [StringLength(150)]
    public string? GivenName { get; set; }

    [StringLength(300)]
    public string? MiddleNames { get; set; }

    [StringLength(150)]
    public string? FamilyName { get; set; }

    public DateTime? DateOfBirth { get; set; }

    public bool IsMinor { get; set; }
}


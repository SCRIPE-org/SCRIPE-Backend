using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>Full replacement for a Person's canonical identity fields.</summary>
public sealed class UpdatePersonRequest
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

    public bool? IsMinor { get; set; }

    /// <summary>Required 16-byte base64 token from GET /api/v1/Parties/{id}/profile.</summary>
    public byte[]? RowVersion { get; set; }
}


using System.ComponentModel.DataAnnotations;

namespace PartyKernel.Application.DTOs;

/// <summary>Full replacement for an Organization's canonical identity fields.</summary>
public sealed class UpdateOrganizationRequest
{
    [Required, StringLength(300, MinimumLength = 1)]
    public string LegalName { get; set; } = null!;

    [StringLength(300)]
    public string? DisplayName { get; set; }

    [StringLength(100)]
    public string? TaxId { get; set; }

    public byte[]? RowVersion { get; set; }
}

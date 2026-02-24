using System.ComponentModel.DataAnnotations;

namespace Entitlements.Application.DTOs;

/// <summary>Request body for assigning an edition to a tenant.</summary>
public sealed record AssignEditionRequest
{
    /// <summary>Encrypted Edition ID to assign.</summary>
    [Required]
    public string EditionId { get; init; } = string.Empty;
}

/// <summary>Request body for changing a tenant's edition.</summary>
public sealed record ChangeEditionRequest
{
    /// <summary>Encrypted Edition ID to switch to.</summary>
    [Required]
    public string EditionId { get; init; } = string.Empty;
}

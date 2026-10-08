
using System.ComponentModel.DataAnnotations;

namespace Entitlements.Application.DTOs;

/// <summary>Request body for setting a feature override on a tenant.</summary>
/// <summary>
/// Represents the SetOverrideRequest type.
/// </summary>
public sealed record SetOverrideRequest
{
    /// <summary>The override value (string representation).</summary>
    [Required]
    public string Value { get; init; } = string.Empty;

    /// <summary>Optional reason for the override (e.g., "Sales deal #1234").</summary>
    public string? Reason { get; init; }
}

using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Per-registry presentation override for record View details and Edit modes (S05 Amendment A).
/// A null property inherits the caller's global personal preference.
/// </summary>
/// <param name="ViewMode">Optional registry-specific view mode override, or null to inherit global.</param>
/// <param name="EditMode">Optional registry-specific edit mode override, or null to inherit global.</param>
public sealed record RecordDisplayRegistryOverrideDto(
    [MaxLength(32)] string? ViewMode = null,
    [MaxLength(32)] string? EditMode = null
);

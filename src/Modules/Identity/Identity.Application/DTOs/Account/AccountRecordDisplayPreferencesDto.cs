using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Global personal defaults for record View details and Edit presentation modes (S05 Amendment A).
/// Owned by the My Account personal preferences scope.
/// </summary>
/// <param name="ViewMode">Default presentation mode for viewing record details ("adaptive", "full_page", "side_sheet", "split_view", or "expanded_row").</param>
/// <param name="EditMode">Default presentation mode for editing records ("adaptive", "full_page", "side_sheet", or "dialog").</param>
public sealed record RecordDisplayGlobalPreferenceDto(
    [MaxLength(32)] string ViewMode = "adaptive",
    [MaxLength(32)] string EditMode = "adaptive"
);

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

/// <summary>
/// Effective S05 record presentation preferences for the caller's current operating context.
/// Stored independently of Saved Views / Saved Presets and Startup Preferences.
/// </summary>
/// <param name="Global">Global personal record display defaults for the active context.</param>
/// <param name="Registries">Per-registry record display overrides keyed by stable registry key (e.g. "crm.leads").</param>
public sealed record AccountRecordDisplayPreferencesDto(
    RecordDisplayGlobalPreferenceDto Global,
    IReadOnlyDictionary<string, RecordDisplayRegistryOverrideDto> Registries
);

/// <summary>
/// Atomic patch payload for <c>PATCH /api/v1/account/preferences/record-display</c>.
/// Rejects unknown or retired cosmetic skin keys via strict unmapped-member handling.
/// </summary>
/// <param name="GlobalViewMode">Optional global view mode update.</param>
/// <param name="GlobalEditMode">Optional global edit mode update.</param>
/// <param name="ResetGlobal">When true, resets only the global defaults to adaptive without removing registry overrides.</param>
/// <param name="RegistryKey">Optional target registry key (e.g. "crm.leads") for a single-table override or reset.</param>
/// <param name="RegistryViewMode">Optional registry-specific view mode override ("inherit" clears the view override).</param>
/// <param name="RegistryEditMode">Optional registry-specific edit mode override ("inherit" clears the edit override).</param>
/// <param name="ResetRegistryOverride">When true, deletes only the target registry override without mutating global preferences or sibling registries.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PatchAccountRecordDisplayPreferencesRequest(
    [MaxLength(32)] string? GlobalViewMode = null,
    [MaxLength(32)] string? GlobalEditMode = null,
    bool ResetGlobal = false,
    [MaxLength(64)] string? RegistryKey = null,
    [MaxLength(32)] string? RegistryViewMode = null,
    [MaxLength(32)] string? RegistryEditMode = null,
    bool ResetRegistryOverride = false
)
{
    /// <summary>
    /// Gets or sets the optimistic concurrency token for the administrator preference record.
    /// Required when updating an existing preference row.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}

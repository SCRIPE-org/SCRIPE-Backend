using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Identity.Application.DTOs.Account;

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

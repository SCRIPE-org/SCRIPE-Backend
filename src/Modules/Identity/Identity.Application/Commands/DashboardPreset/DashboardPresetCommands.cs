using AstraFlow.Mediator;
using Identity.Application.DTOs.Tenant;
using Core.Application.Common;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Query to get all dashboard presets visible to the current tenant/admin.
/// </summary>
public sealed record GetDashboardPresetsQuery() : IRequest<Result<List<DashboardPresetListResponse>>>;

// ═══════════════════════════════════════════════════════════
// DASHBOARD PRESET COMMANDS
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Save the current tenant's DashboardThemeJson as a named preset.
/// Creates a snapshot preset owned by the current tenant.
/// </summary>
public sealed record SaveDashboardPresetCommand(
    string Name,
    string? Description = null,
    string? Category = null,
    string? AccentColor = null,
    string? TagsJson = null
) : IRequest<Result<string>>; // Returns encrypted ID

/// <summary>
/// Apply a dashboard preset to the current tenant's DashboardThemeJson.
/// Copies the preset's ThemeDataJson into the tenant's settings.
/// </summary>
public sealed record ApplyDashboardPresetCommand(
    string PresetId
) : IRequest<Result>;

/// <summary>
/// Delete a tenant-owned dashboard preset (cannot delete system presets).
/// </summary>
public sealed record DeleteDashboardPresetCommand(
    string PresetId
) : IRequest<Result>;

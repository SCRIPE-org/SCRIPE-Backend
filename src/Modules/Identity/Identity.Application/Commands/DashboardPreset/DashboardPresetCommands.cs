using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Query to get all dashboard presets visible to the current tenant/admin.
/// </summary>
public sealed record GetDashboardPresetsQuery()
    : ICommand<List<DashboardPresetListResponse>>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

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
) : ICommand<string>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["SaveDashboardPreset:"];
} // Returns encrypted ID

/// <summary>
/// Apply a dashboard preset to the current tenant's DashboardThemeJson.
/// Copies the preset's ThemeDataJson into the tenant's settings.
/// </summary>
public sealed record ApplyDashboardPresetCommand(string PresetId) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Delete a tenant-owned dashboard preset (cannot delete system presets).
/// </summary>
public sealed record DeleteDashboardPresetCommand(string PresetId) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

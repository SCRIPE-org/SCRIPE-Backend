using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Apply a dashboard preset to the current tenant's DashboardThemeJson.
/// Copies the preset's ThemeDataJson into the tenant's settings.
/// </summary>
public sealed record ApplyDashboardPresetCommand(string PresetId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a dashboard preset is applied.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["DashboardPresets:", "TenantSettings:", "TenantBranding:"];
}

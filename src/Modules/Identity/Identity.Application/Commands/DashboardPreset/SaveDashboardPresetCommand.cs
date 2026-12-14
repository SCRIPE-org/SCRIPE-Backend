using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Save the current tenant's DashboardThemeJson as a named preset.
/// Creates a snapshot preset owned by the current tenant. Returns encrypted ID.
/// </summary>
public sealed record SaveDashboardPresetCommand(
    string Name,
    string? Description = null,
    string? Category = null,
    string? AccentColor = null,
    string? TagsJson = null
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Feature key gating dashboard preset operations for tenant editions.</summary>
    public string RequiredFeatureName => "Identity.DashboardBuilder.Presets.Enabled";

    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a dashboard preset is saved.</summary>
    public string[] CachePrefixesToInvalidate => ["SaveDashboardPreset:", "DashboardPresets:"];
}

using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Delete a tenant-owned dashboard preset (cannot delete system presets).
/// </summary>
public sealed record DeleteDashboardPresetCommand(string PresetId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a dashboard preset is deleted.</summary>
    public string[] CachePrefixesToInvalidate => ["SaveDashboardPreset:", "DashboardPresets:"];
}

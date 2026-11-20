using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Toggle safe mode for a specific tenant (system admin only).
/// </summary>
public sealed record ToggleSafeModeCommand(string TenantId, bool Enable)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when safe mode changes.</summary>
    public string[] CachePrefixesToInvalidate => ["Tenant:", "TenantBranding:", "TenantSettings:"];
}

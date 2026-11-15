using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Discard the current draft branding (tenant or system level).
/// </summary>
public sealed record DiscardDraftBrandingCommand()
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when draft branding is discarded.</summary>
    public string[] CachePrefixesToInvalidate => ["Tenant:", "TenantBranding:", "TenantSettings:"];
}

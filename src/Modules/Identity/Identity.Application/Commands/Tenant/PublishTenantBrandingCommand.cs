using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Publish draft branding to live with optimistic concurrency.
/// ExpectedVersion must match current SettingsVersion or returns 409.
/// </summary>
public sealed record PublishTenantBrandingCommand(int ExpectedVersion)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when branding is published.</summary>
    public string[] CachePrefixesToInvalidate => ["Tenant:", "TenantBranding:", "TenantSettings:"];
}

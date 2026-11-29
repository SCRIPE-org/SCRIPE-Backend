using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Reset draft branding to one of three baselines:
/// Published — copy live branding to draft (undo all draft changes),
/// GlobalDefault — copy system defaults to draft (tenant admin only),
/// FactoryDefault — copy scripe-default theme to draft (system admin only).
/// </summary>
public sealed record ResetBrandingToDefaultCommand(ResetType Type)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when draft branding is reset.</summary>
    public string[] CachePrefixesToInvalidate => ["Tenant:", "TenantBranding:", "TenantSettings:"];
}

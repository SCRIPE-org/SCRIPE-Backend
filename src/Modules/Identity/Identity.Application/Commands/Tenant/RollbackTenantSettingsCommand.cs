using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Rollback branding to a previous version using audit log.
/// </summary>
public sealed record RollbackTenantSettingsCommand(int TargetVersion)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when settings are rolled back.</summary>
    public string[] CachePrefixesToInvalidate => ["Tenant:", "TenantBranding:", "TenantSettings:"];
}

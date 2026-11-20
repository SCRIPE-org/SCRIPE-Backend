using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Sets a domain as the primary domain for a tenant.
/// </summary>
public sealed record SetPrimaryDomainCommand(string TenantId, string DomainId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the optimistic concurrency token for setting the primary domain.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when the primary domain changes.</summary>
    public string[] CachePrefixesToInvalidate => ["TenantDomains:"];
}

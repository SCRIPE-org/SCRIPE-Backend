using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Removes a custom domain from a tenant. Auto-generated domains cannot be removed.
/// </summary>
public sealed record RemoveTenantDomainCommand(string TenantId, string DomainId)
    : ICommand,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a tenant domain is removed.</summary>
    public string[] CachePrefixesToInvalidate => ["TenantDomains:"];

    /// <summary>Gets the outbound webhook event type dispatched after success.</summary>
    public string WebhookEventType => "tenant_domain.removed";
}

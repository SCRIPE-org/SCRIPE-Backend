using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Updates a domain's configuration (e.g. redirect target and HTTP status code).
/// </summary>
public sealed record UpdateTenantDomainCommand(
    string TenantId,
    string DomainId,
    byte[] RowVersion,
    string? RedirectTo = null,
    int? RedirectStatusCode = null
) : ICommand<TenantDomainResponse>, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a tenant domain is updated.</summary>
    public string[] CachePrefixesToInvalidate => ["TenantDomains:"];

    /// <summary>Gets the outbound webhook event type dispatched after success.</summary>
    public string WebhookEventType => "tenant_domain.updated";
}

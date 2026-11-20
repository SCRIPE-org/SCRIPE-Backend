using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Adds a custom domain to a tenant. Requires Tenancy.CustomDomain.Enabled feature.
/// Supports optional redirection to another domain with HTTP status code (301, 302, 307, 308).
/// </summary>
public sealed record AddTenantDomainCommand(
    string TenantId,
    string Domain,
    string? RedirectTo = null,
    int? RedirectStatusCode = null
) : ICommand<TenantDomainResponse>, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a tenant domain is added.</summary>
    public string[] CachePrefixesToInvalidate => ["TenantDomains:"];

    /// <summary>Gets the outbound webhook event type dispatched after success.</summary>
    public string WebhookEventType => "tenant_domain.added";
}

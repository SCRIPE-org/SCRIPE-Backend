using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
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
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantDomains:"];
    public string WebhookEventType => "tenant_domain.added";
}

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
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantDomains:"];
    public string WebhookEventType => "tenant_domain.updated";
}

/// <summary>
/// Removes a custom domain from a tenant. Auto-generated domains cannot be removed.
/// </summary>
public sealed record RemoveTenantDomainCommand(string TenantId, string DomainId)
    : ICommand,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantDomains:"];
    public string WebhookEventType => "tenant_domain.removed";
}

/// <summary>
/// Sets a domain as the primary domain for a tenant.
/// </summary>
public sealed record SetPrimaryDomainCommand(string TenantId, string DomainId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantDomains:"];
}

/// <summary>
/// Triggers DNS verification for a custom domain.
/// </summary>
public sealed record VerifyTenantDomainCommand(string TenantId, string DomainId)
    : ICommand<TenantDomainResponse>,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantDomains:"];
    public string WebhookEventType => "tenant_domain.verified";
}

/// <summary>
/// Query to get all domains for a tenant.
/// </summary>
public sealed record GetTenantDomainsQuery(string TenantId)
    : ICommand<TenantDomainsListResponse>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

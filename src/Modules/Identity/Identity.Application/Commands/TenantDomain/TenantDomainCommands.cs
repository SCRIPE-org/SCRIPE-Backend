using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Adds a custom domain to a tenant. Requires Tenancy.CustomDomain.Enabled feature.
/// </summary>
public sealed record AddTenantDomainCommand(
    string TenantId,
    string Domain
) : ICommand<TenantDomainResponse>, IWebhookEmitter
{
    public string WebhookEventType => "tenant_domain.added";
}

/// <summary>
/// Removes a custom domain from a tenant. Auto-generated domains cannot be removed.
/// </summary>
public sealed record RemoveTenantDomainCommand(
    string TenantId,
    string DomainId
) : ICommand, IWebhookEmitter
{
    public string WebhookEventType => "tenant_domain.removed";
}

/// <summary>
/// Sets a domain as the primary domain for a tenant.
/// </summary>
public sealed record SetPrimaryDomainCommand(
    string TenantId,
    string DomainId
) : ICommand;

/// <summary>
/// Triggers DNS verification for a custom domain.
/// </summary>
public sealed record VerifyTenantDomainCommand(
    string TenantId,
    string DomainId
) : ICommand<TenantDomainResponse>, IWebhookEmitter
{
    public string WebhookEventType => "tenant_domain.verified";
}

/// <summary>
/// Query to get all domains for a tenant.
/// </summary>
public sealed record GetTenantDomainsQuery(
    string TenantId
) : IQuery<TenantDomainsListResponse>;

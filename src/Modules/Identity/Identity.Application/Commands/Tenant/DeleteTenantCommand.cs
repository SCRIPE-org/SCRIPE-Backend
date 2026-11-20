using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Delete a tenant (soft delete).
/// </summary>
/// <param name="Id">Encrypted tenant ID.</param>
/// <param name="CascadeChildren">If true, soft delete all descendant tenants, their admins, and roles.</param>
public sealed record DeleteTenantCommand(string Id, bool CascadeChildren = false)
    : ICommand,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a tenant is deleted.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Tenant:", "Admin:", "Roles:", "AuthorizedNavigation:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "tenant.deleted";
}

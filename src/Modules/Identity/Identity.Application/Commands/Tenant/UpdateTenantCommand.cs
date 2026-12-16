using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Update an existing tenant.
/// </summary>
public sealed record UpdateTenantCommand(
    string Id,
    string Name,
    string? Description,
    string? Address,
    bool IsActive,
    string? CountryCode = null,
    string? TimeZone = null
) : ICommand, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the tenant record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when a tenant is updated.</summary>
    public string[] CachePrefixesToInvalidate => ["Tenant:", "TenantSettings:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "tenant.updated";
}

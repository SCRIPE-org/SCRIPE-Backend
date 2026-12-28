using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Command payload record used to activate or deactivate a customer account.
/// </summary>
public sealed record SetCustomerAccountActiveCommand(string Id, bool IsActive)
    : ICommand,
        IWebhookEmitterDynamic,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the optimistic concurrency token for the customer account record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a customer account's active status changes.</summary>
    public string[] CachePrefixesToInvalidate => ["CustomerAccount:"];

    /// <summary>Resolves the webhook event type for activation vs deactivation.</summary>
    public string ResolveWebhookEventType() =>
        IsActive ? "customer_account.unblocked" : "customer_account.blocked";
}
